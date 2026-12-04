namespace Findx.WebHost.Aspect;

/// <summary>
///     机器接口（AOP 示例）
/// </summary>
public interface IMachine
{
    /// <summary>
    ///     购买
    /// </summary>
    /// <param name="price">单价</param>
    /// <returns>是否成功</returns>
    bool Buy(double price);

    /// <summary>
    ///     采购
    /// </summary>
    /// <param name="count">数量</param>
    void Purchase(int count);
}