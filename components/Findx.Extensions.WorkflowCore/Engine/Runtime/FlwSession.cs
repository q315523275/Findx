using Findx.Data;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Storage;
using FreeSql.Internal;
using Microsoft.Extensions.Logging;

namespace Findx.Extensions.WorkflowCore.Engine.Runtime;

/// <summary>
///     一次流程操作的作用域：承载工作单元与"提交后回调"队列
///     <para>此前这两样是引擎上的可变字段（<c>_postCommit</c> / <c>_store.CurrentUnitOfWork</c>），
///     靠"每个入口重新赋值"维持正确性；改成显式对象后，作用域边界写进类型里，读代码不用再猜</para>
/// </summary>
public sealed class FlwSession: IAsyncDisposable
{
    private readonly FlwStore _store;
    private readonly FlwPostCommitQueue _postCommit = new();
    private readonly bool _ownsUnitOfWork;

    private FlwSession(FlwStore store, IUnitOfWork unitOfWork, bool ownsUnitOfWork)
    {
        _store = store;
        UnitOfWork = unitOfWork;
        _ownsUnitOfWork = ownsUnitOfWork;
    }

    /// <summary>
    ///     本次操作的工作单元（业务适配器回写单据时复用，保证与流程推进同事务）
    /// </summary>
    public IUnitOfWork UnitOfWork { get; }

    /// <summary>
    ///     登记一个提交成功后才执行的回调（通知、监听器等副作用）
    /// </summary>
    public void Enqueue(Func<CancellationToken, Task> callback)
    {
        _postCommit.Add(callback);
    }

    /// <summary>
    ///     开启会话：创建或复用同源工作单元，并记录本次会话是否拥有其释放权
    /// </summary>
    public static async Task<FlwSession> BeginAsync(IUnitOfWorkManager unitOfWorkManager, FlwStore store,
        CancellationToken cancellationToken = default)
    {
        var existingUnitOfWorks = (await unitOfWorkManager.GetAllUnitOfWorkAsync(cancellationToken)).ToList();
        var unitOfWork = await unitOfWorkManager.GetEntityUnitOfWorkAsync<FlwInstanceInfo>(true, cancellationToken);
        var ownsUnitOfWork = existingUnitOfWorks.All(x => !ReferenceEquals(x, unitOfWork));
        store.AttachUnitOfWork(unitOfWork);
        return new FlwSession(store, unitOfWork, ownsUnitOfWork);
    }

    /// <summary>
    ///     提交工作单元
    /// </summary>
    public Task CommitAsync(CancellationToken cancellationToken = default)
    {
        return UnitOfWork.CommitAsync(cancellationToken);
    }

    /// <summary>
    ///     回滚工作单元
    /// </summary>
    public Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        return UnitOfWork.RollbackAsync(cancellationToken);
    }

    /// <summary>
    ///     执行并清空提交后回调；单个回调用失败只记日志
    /// </summary>
    public Task FlushAsync(ILogger logger, CancellationToken cancellationToken = default)
    {
        return _postCommit.FlushAsync(logger, cancellationToken);
    }

    /// <summary>
    ///     释放会话：仅创建者释放工作单元，嵌套会话不得回滚或释放外层事务
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        _store.AttachUnitOfWork(null);
        if (!_ownsUnitOfWork) return;

        //  只有本次会话创建的工作单元才能从作用域缓存移除并释放。
        //  嵌套提交只是弹出事务标识，不代表拥有外层事务；若在这里释放共享实例，会把外层业务一起回滚。
        _store.DetachUnitOfWorkFromScope();
        await UnitOfWork.DisposeAsync();
    }

    /// <summary>
    ///     在会话中执行一次写操作：开启 → 执行 → 提交 → 提交后回调；异常回滚后原样抛出
    /// </summary>
    /// <param name="unitOfWorkManager">工作单元管理器</param>
    /// <param name="store">工作流存储</param>
    /// <param name="logger">提交后回调失败时的记录器</param>
    /// <param name="action">业务动作（拿到的 session 已绑定工作单元）</param>
    /// <param name="cancellationToken">取消标记</param>
    public static async Task<T> RunAsync<T>(IUnitOfWorkManager unitOfWorkManager, FlwStore store, ILogger logger,
        Func<FlwSession, Task<T>> action, CancellationToken cancellationToken = default)
    {
        await using var session = await BeginAsync(unitOfWorkManager, store, cancellationToken);

        T result;
        try
        {
            result = await action(session);
            await session.CommitAsync(cancellationToken);
        }
        catch (DbUpdateVersionException)
        {
            //  FreeSql 的行级乐观锁：UPDATE 带 Version 条件，影响 0 行即抛此异常。
            //  这里翻译成业务提示，否则审批人看到的是英文堆栈（或 500）
            await SafeRollbackAsync(session, logger, cancellationToken);
            throw new FlwEngineException("该流程已被其他人处理，请刷新后重试");
        }
        catch (Exception ex) when (IsActiveBusinessDuplicated(ex))
        {
            //  一单一流程的最终兜底：uk_flw_active_business 唯一索引（数据库级）。
            //  进程内的 KeyedGateTable 只在单进程内串行化，多实例部署下两个请求会同时通过
            //  「无在途实例」的前置检查，最终由这条索引拦住。这里翻译成业务提示，
            //  否则用户看到的是 "Duplicate entry 'wms.outbound:123' for key ..."
            await SafeRollbackAsync(session, logger, cancellationToken);
            throw new FlwEngineException("该单据已有审批中的流程，请勿重复发起");
        }
        catch
        {
            await SafeRollbackAsync(session, logger, cancellationToken);
            throw;
        }

        //  提交后再发通知；单个失败不影响已提交的数据
        await session.FlushAsync(logger, cancellationToken);
        return result;
    }

    /// <summary>
    ///     判断异常是否为「同一业务单据已有在途流程」的唯一索引冲突
    /// </summary>
    /// <param name="ex">待判断异常（会沿 InnerException 链查找）</param>
    /// <returns></returns>
    private static bool IsActiveBusinessDuplicated(Exception ex)
    {
        //  按索引名识别：不同数据库的冲突文案差异很大（MySQL「Duplicate entry」、
        //  PostgreSQL「duplicate key value violates unique constraint」），索引名由本框架定义，稳定
        for (var current = ex; current != null; current = current.InnerException)
        {
            if (current.Message?.Contains("uk_flw_active_business", StringComparison.OrdinalIgnoreCase) == true)
                return true;
        }
        return false;
    }

    /// <summary>
    ///     安全回滚：回滚本身失败只记日志，不能覆盖真正的业务异常
    /// </summary>
    /// <remarks>
    ///     回滚出错（例如工作单元状态已乱）时若直接抛出，调用方看到的是「Stack empty」这类
    ///     框架内部错误，而真正的业务失败原因被吞掉，排查时完全无从下手。
    /// </remarks>
    private static async Task SafeRollbackAsync(FlwSession session, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            await session.RollbackAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "流程操作失败后回滚异常，已忽略以免覆盖原始异常");
        }
    }

    /// <summary>
    ///     在会话中执行一次无返回值的写操作
    /// </summary>
    public static Task RunAsync(IUnitOfWorkManager unitOfWorkManager, FlwStore store, ILogger logger,
        Func<FlwSession, Task> action, CancellationToken cancellationToken = default)
    {
        return RunAsync(unitOfWorkManager, store, logger, async session =>
        {
            await action(session);
            return true;
        }, cancellationToken);
    }
}
