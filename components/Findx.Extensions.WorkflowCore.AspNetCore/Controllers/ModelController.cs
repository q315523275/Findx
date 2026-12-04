using System.Collections.Concurrent;
using System.ComponentModel;
using System.Linq.Expressions;
using Findx.AspNetCore.Mvc;
using Findx.Data;
using Findx.Expressions;
using Findx.Extensions.WorkflowCore.Dtos.Model;
using Findx.Extensions.WorkflowCore.Engine.Business;
using Findx.Extensions.WorkflowCore.Engine.Model;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Mapping;
using Findx.NewId;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Findx.Extensions.WorkflowCore.AspNetCore.Controllers;

/// <summary>
///     工作流-模型管理
/// </summary>
[Area("flw")]
[Route("api/[area]/model")]
[Authorize]
[ApiExplorerSettings(GroupName = "Workflow"), Tags("工作流-模型管理"), Description("工作流-模型管理")]
public class ModelController: AreaApiControllerBase
{
    //  发布互斥：同一 businessType 的「查冲突 + 停用旧版 + 发布」必须串行，否则并发发布
    //  两个不同 Code 的流程可同时通过冲突检查，产生两条 Status=1。Controller 是瞬态的，锁必须静态。
    //  发布是低频管理操作，单机内存锁足够；多 Pod 部署若需强一致，应下沉为数据库唯一约束。
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> PublishLocks = new(StringComparer.OrdinalIgnoreCase);

    private readonly FlwBusinessAdapterRegistry _adapters;
    private readonly IKeyGenerator<long> _keyGenerator;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="adapters">业务模块注册表，可为空（宿主未注册任何 IFlwBusinessAdapter）</param>
    /// <param name="keyGenerator">主键生成器：新增模型与历史快照必须显式生成雪花 Id</param>
    public ModelController(IKeyGenerator<long> keyGenerator, FlwBusinessAdapterRegistry adapters = null)
    {
        _keyGenerator = keyGenerator;
        _adapters = adapters;
    }

    /// <summary>
    ///     构建分页查询条件
    /// </summary>
    /// <param name="req"></param>
    /// <returns></returns>
    private Expression<Func<FlwProcessInfo, bool>> CreateWhereExpression(ModelQueryDto req)
    {
        var whereExp = PredicateBuilder.New<FlwProcessInfo>()
                                       .AndIf(req.Name.IsNotNullOrWhiteSpace(), x => x.Name.Contains(req.Name));
        return whereExp.Build();
    }

    /// <summary>
    ///     构建分页查询条件
    /// </summary>
    /// <param name="request"></param>
    /// <returns></returns>
    private IEnumerable<SortCondition<FlwProcessInfo>> CreateOrderExpression(ModelQueryDto request)
    {
        var orderExp = SortConditionBuilder.New<FlwProcessInfo>();
        if (request is SortCondition sortCondition && sortCondition.SortField.IsNotNullOrWhiteSpace())
            orderExp.Order(request.SortField, request.SortDirection);
        return orderExp.OrderBy(it => it.Id).Build();
    }
    
    /// <summary>
    ///     已注册的业务模块列表
    ///     <para>审批管理「基础信息」选择业务模块时使用；集合来自宿主注册的全部 IFlwBusinessAdapter 实现</para>
    /// </summary>
    /// <returns></returns>
    [HttpGet("business-types")]
    [Description("业务模块列表")]
    public CommonResult BusinessTypes()
    {
        var adapters = _adapters?.Adapters ?? [];
        var rows = adapters.Where(x => x != null && !string.IsNullOrWhiteSpace(x.BusinessType))
                           .Select(x => new BusinessTypeVo
                           {
                               BusinessType = x.BusinessType,
                               DisplayName = string.IsNullOrWhiteSpace(x.DisplayName) ? x.BusinessType : x.DisplayName
                           }).OrderBy(x => x.DisplayName).ToList();
        return CommonResult.Success(rows);
    }

    /// <summary>
    ///     业务单据可用的条件字段（流程设计器条件分支下拉用）
    /// </summary>
    /// <param name="businessType">业务类型标识，如 pms.order</param>
    [HttpGet("business-fields")]
    [Description("业务条件字段")]
    public CommonResult BusinessFields([FromQuery] string businessType)
    {
        var adapter = _adapters?.Get(businessType);
        var rows = adapter?.GetFields() ?? [];
        return CommonResult.Success(rows);
    }

    /// <summary>
    ///     分页查询
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("page")]
    [Description("模型分页")]
    public async Task<CommonResult> PageAsync([FromQuery] ModelPageQueryDto req, CancellationToken cancellationToken)
    {
        var repo = GetRepository<FlwProcessInfo, long>();

        var whereExpression = CreateWhereExpression(req);
        var orderByExpression = CreateOrderExpression(req);

        //  先分页实体再映射 DTO：直接 ToListAsync<ModelSimplifyDto> 时 Id 映射不到，列表拿不到主键就无法发布
        var paged = await repo.PagedAsync(req.PageNo, req.PageSize, whereExpression, selectExpression: x => new ModelSimplifyDto { HasForm = !string.IsNullOrWhiteSpace(x.FormSchema) }, 
                                    sortConditions: orderByExpression, cancellationToken: cancellationToken);
        return CommonResult.Success(paged);
    }

    /// <summary>
    ///     新增模型
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("add")]
    [Description("新增模型")]
    public async Task<CommonResult> AddAsync([FromBody] ModelAddDto req, CancellationToken cancellationToken)
    {
        var repo = GetRepository<FlwProcessInfo, long>();
        
        var model = req.MapTo<FlwProcessInfo>();
        model.CheckCreationAudited<FlwProcessInfo, long>(HttpContext.User);
        model.CheckOrg<FlwProcessInfo, long>(HttpContext.User);
        model.CheckOwner<FlwProcessInfo, long>(HttpContext.User);
        model.CheckTenant<FlwProcessInfo, Guid>(HttpContext.User);
        //  必须显式生成雪花 Id：仓储 InsertAsync 不补主键，SetEmptyKey 在宿主内可能取不到生成器，
        //  漏掉这一步新增模型会以 Id=0 落库，第二次新增直接主键冲突
        model.Id = _keyGenerator.Create();

        await repo.InsertAsync(model, cancellationToken);

        return CommonResult.Success(model.Id);
    }
    
    /// <summary>
    ///     编辑模型
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("edit")]
    [Description("编辑模型")]
    public async Task<CommonResult> EditAsync([FromBody] ModelEditDto req, CancellationToken cancellationToken)
    {
        var repo = GetRepository<FlwProcessInfo, long>();

        var existing = await repo.GetAsync(req.Id, cancellationToken);
        if (existing == null) return CommonResult.Fail("404", "流程模型不存在");
        //  历史版本只读：允许改动就失去"历史"意义，回溯也就无从谈起（要改请复制后修改）
        if (existing.Status == 2) return CommonResult.Fail("flow.history.readonly", "历史版本只读，请复制该版本后再修改");

        //  MapTo 是就地映射（Mapster 的 source.Adapt(target)），调用后 existing 的字段已被
        //  请求内容覆盖，且返回的就是同一个实例。所以「旧内容 / 旧版本」必须在映射前取出来，
        //  否则下面比较的是自己和自己，永远判定为「内容未变化」——升版与历史快照从不触发。
        var previousContent = existing.ModelContent;
        var previousVersion = existing.Version;

        var model = req.MapTo(existing);
        model.CheckUpdateAudited<FlwProcessInfo, long>(HttpContext.User);

        //  版本口径：每次"已发布过的流程"内容发生变化就升一版，旧内容冻结为历史版本。
        //  在途实例各自持有启动时的模型快照（flw_ext_instance.ModelContent），
        //  所以改定义只会影响新发起的单据，不会让已在跑的流程断掉。
        //
        //  判定用 Version 而不是 Status==1：停用态（Status=0）也有 Version>0（曾发布过），
        //  此时不升版会让同一个版本号先后对应两份内容，历史版本链断掉、回溯发布也无从选择。
        //  只有从未发布过（Version<=0）的模型才允许自由修改内容。
        var contentChanged = !string.Equals(previousContent, model.ModelContent, StringComparison.Ordinal);
        var everPublished = previousVersion > 0;
        var version = previousVersion <= 0 ? 1 : previousVersion;
        if (contentChanged && everPublished)
        {
            await SnapshotHistoryAsync(repo, existing, previousContent, previousVersion, cancellationToken);
            version++;
        }

        //  显式更新列：Attach(Clone) + Save 的变更比对在这种"整对象覆盖"场景下检测不出差异
        await repo.UpdateColumnsAsync(x => new FlwProcessInfo
        {
            Name = model.Name,
            Icon = model.Icon,
            Type = model.Type,
            InstanceUrl = model.InstanceUrl,
            BusinessType = model.BusinessType,
            FormSchema = model.FormSchema,
            ModelContent = model.ModelContent,
            UseScope = model.UseScope,
            Sort = model.Sort,
            GroupName = model.GroupName,
            Comments = model.Comments,
            Version = version,
            LastUpdater = model.LastUpdater,
            LastUpdaterId = model.LastUpdaterId,
            LastUpdatedTime = model.LastUpdatedTime
        }, x => x.Id == model.Id, cancellationToken);

        return CommonResult.Success(new { version });
    }

    /// <summary>
    ///     把指定内容冻结成一条历史版本记录
    ///     <para>复制整行只换主键：名称/编码/分组/表单/租户与创建信息全部保留，回溯时可直接重新发布该行</para>
    ///     <para>内容与版本由调用方显式传入：调用点上的实体已被"就地映射"覆盖成新内容，
    ///     若从实体上取会存成新内容，历史版本就失去意义</para>
    /// </summary>
    /// <param name="repo">流程定义仓储</param>
    /// <param name="source">要被覆盖的已发布记录（其它字段的来源）</param>
    /// <param name="content">要冻结的旧模型内容</param>
    /// <param name="version">要冻结的旧版本号</param>
    /// <param name="cancellationToken">取消标记</param>
    private async Task SnapshotHistoryAsync(IRepository<FlwProcessInfo, long> repo, FlwProcessInfo source,
        string content, int version, CancellationToken cancellationToken)
    {
        var history = source.Clone();
        history.Id = _keyGenerator.Create();
        history.Status = 2;
        history.ModelContent = content;
        history.Version = version <= 0 ? 1 : version;
        await repo.InsertAsync(history, cancellationToken);
    }

    /// <summary>
    ///     模型详情（含模型 JSON 内容）
    /// </summary>
    /// <param name="id"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("detail")]
    [Description("模型详情")]
    public async Task<CommonResult> DetailAsync([FromQuery] long id, CancellationToken cancellationToken)
    {
        var repo = GetRepository<FlwProcessInfo, long>();
        var model = await repo.GetAsync(id, cancellationToken);
        if (model == null) return CommonResult.Fail("404", "流程模型不存在");

        return CommonResult.Success(model);
    }

    /// <summary>
    ///     发布模型：校验模型 JSON，同编码的其它可用版本置为历史版本，当前记录升级版本并置为可用
    /// </summary>
    /// <param name="id"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("publish")]
    [Description("发布模型")]
    public async Task<CommonResult> PublishAsync([FromQuery] long id, CancellationToken cancellationToken)
    {
        var repo = GetRepository<FlwProcessInfo, long>();

        var model = await repo.GetAsync(id, cancellationToken);
        if (model == null) return CommonResult.Fail("404", "流程模型不存在");

        try
        {
            FlwModelParser.Parse(model.ModelContent, model.Code, model.Name, model.Type);
        }
        catch (FlwModelException ex)
        {
            return CommonResult.Fail("500", ex.Message);
        }

        //  按业务类型（无业务类型时退化为流程编码）加锁，串行化冲突检查与发布，避免并发双生效
        var lockKey = string.IsNullOrWhiteSpace(model.BusinessType) ? $"code:{model.Code}" : $"bt:{model.BusinessType}";
        var gate = PublishLocks.GetOrAdd(lockKey, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            //  锁内重新读取：等待期间模型可能被其它请求改动
            model = await repo.GetAsync(id, cancellationToken);
            if (model == null) return CommonResult.Fail("404", "流程模型不存在");

            var sameCodeModels = await repo.SelectAsync(x => x.Code == model.Code && x.Id != model.Id, cancellationToken: cancellationToken);

            //  同一业务类型只允许一条生效流程：否则 FindProcessAsync 只能按版本/Id 兜底挑一条，
            //  等于悄悄抢占，发起时会用错流程。要切换请先停用旧流程。
            if (!string.IsNullOrWhiteSpace(model.BusinessType))
            {
                var conflicts = await repo.SelectAsync(x => x.BusinessType == model.BusinessType && x.Code != model.Code && x.Status == 1, cancellationToken: cancellationToken);
                if (conflicts is { Count: > 0 })
                {
                    return CommonResult.Fail("flow.business.occupied",
                        $"业务模块[{model.BusinessType}]已有生效流程：{string.Join("、", conflicts.Select(x => x.Name))}，请先停用后再发布");
                }
            }

            foreach (var item in sameCodeModels.Where(x => x.Status == 1))
            {
                item.Status = 2;
                item.CheckUpdateAudited<FlwProcessInfo, long>(HttpContext.User);
                await repo.UpdateAsync(item, cancellationToken: cancellationToken);
            }

            //  版本号按同编码最大版本 +1 递增：复制出来的新版本、回溯发布的历史版本都不会与旧版本重号
            var maxOtherVersion = sameCodeModels.Select(x => x.Version).DefaultIfEmpty(0).Max();
            var version = model.Version <= 0 ? 0 : model.Version;
            if (version <= maxOtherVersion) version = maxOtherVersion + 1;

            model.Version = version;
            model.Status = 1;
            model.CheckUpdateAudited<FlwProcessInfo, long>(HttpContext.User);
            //  Attach + Save 走的是"比对变更列"路径，这里 Attach 的是已改过的副本，比对不出差异，状态不会落库
            await repo.UpdateColumnsAsync(x => new FlwProcessInfo
            {
                Status = 1,
                Version = model.Version,
                LastUpdater = model.LastUpdater,
                LastUpdaterId = model.LastUpdaterId,
                LastUpdatedTime = model.LastUpdatedTime
            }, x => x.Id == model.Id, cancellationToken);

            return CommonResult.Success();
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    ///     停用流程：仅影响新发起，在途实例按各自快照继续走完；停用后可重新发布或删除
    /// </summary>
    /// <param name="id">流程模型 Id</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("disable")]
    [Description("停用模型")]
    public async Task<CommonResult> DisableAsync([FromQuery] long id, CancellationToken cancellationToken)
    {
        var repo = GetRepository<FlwProcessInfo, long>();

        var model = await repo.GetAsync(id, cancellationToken);
        if (model == null) return CommonResult.Fail("404", "流程模型不存在");
        if (model.Status == 2) return CommonResult.Fail("flow.history.readonly", "历史版本无需停用，直接发布目标版本即可");
        if (model.Status != 1) return CommonResult.Fail("flow.not.published", $"流程[{model.Name}]当前不是生效状态");

        model.CheckUpdateAudited<FlwProcessInfo, long>(HttpContext.User);
        await repo.UpdateColumnsAsync(x => new FlwProcessInfo
        {
            Status = 0,
            LastUpdater = model.LastUpdater,
            LastUpdaterId = model.LastUpdaterId,
            LastUpdatedTime = model.LastUpdatedTime
        }, x => x.Id == model.Id, cancellationToken);

        return CommonResult.Success();
    }

    /// <summary>
    ///     删除模型
    ///     <para>已发布（Status=1）的流程不允许删除，避免在途实例失去流程定义；需先停用</para>
    /// </summary>
    /// <param name="req">要删除的模型 Id 集合</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("delete")]
    [Description("删除模型")]
    public async Task<CommonResult> DeleteAsync([FromBody] List<long> req, CancellationToken cancellationToken)
    {
        if (req is not { Count: > 0 }) return CommonResult.Fail("400", "请选择要删除的流程");

        var repo = GetRepository<FlwProcessInfo, long>();
        var models = await repo.SelectAsync(x => req.Contains(x.Id), cancellationToken: cancellationToken);
        if (models.Count == 0) return CommonResult.Fail("404", "流程模型不存在");

        var published = models.Where(x => x.Status == 1).Select(x => x.Name).ToList();
        if (published.Count > 0)
            return CommonResult.Fail("flow.published", $"已发布的流程不能删除，请先停用：{string.Join("、", published)}");

        await repo.DeleteAsync(x => req.Contains(x.Id), cancellationToken);
        return CommonResult.Success();
    }
}