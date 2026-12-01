using Findx.Extensions;

namespace Findx.Data;

/// <summary>
///     作用域词典
/// </summary>
public static class ScopedDictionaryExtensions
{
    /// <summary>
    ///     获取连接串的UnitOfWork
    /// </summary>
    public static IUnitOfWork GetUnitOfWork(this ScopedDictionary dict, string primary)
    {
        return dict.TryGetValue<IUnitOfWork>($"UnitOfWork_Primary_{primary}", out var uow) ? uow : null;
    }

    /// <summary>
    ///     设置连接串的UnitOfWork
    /// </summary>
    public static void SetUnitOfWork(this ScopedDictionary dict, string primary, IUnitOfWork unitOfWork)
    {
        dict.TryAdd($"UnitOfWork_Primary_{primary}", unitOfWork);
    }
    
    /// <summary>
    ///     获取所有连接串的UnitOfWork
    /// </summary>
    public static IEnumerable<IUnitOfWork> GetAllUnitOfWork(this ScopedDictionary dict)
    {
        return dict.Where(m => m.Key.StartsWith("UnitOfWork_Primary_")).Select(m => m.Value as IUnitOfWork);
    }

    /// <summary>
    ///     从作用域缓存中移除指定工作单元
    /// </summary>
    /// <remarks>
    ///     工作单元一旦释放就不能再被复用：缓存用 <c>TryAdd</c> 写入，
    ///     不主动移除的话同一作用域内后续请求会拿到已释放实例（事务对象仍非空但连接已归还），
    ///     表现为异常或「写操作不再开启事务」。主动移除后，后续调用会新建工作单元。
    /// </remarks>
    /// <param name="dict">作用域词典</param>
    /// <param name="unitOfWork">要移除的工作单元</param>
    public static void RemoveUnitOfWork(this ScopedDictionary dict, IUnitOfWork unitOfWork)
    {
        if (dict == null || unitOfWork == null) return;

        var keys = dict.Where(m => m.Key.StartsWith("UnitOfWork_Primary_") && ReferenceEquals(m.Value, unitOfWork))
                       .Select(m => m.Key)
                       .ToList();
        foreach (var key in keys) dict.TryRemove(key, out _);
    }
}