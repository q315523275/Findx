using Findx.Common;
using Findx.Messaging;

namespace Findx.WebHost.EventHandlers;

/// <summary>
///     订单支付完成事件
/// </summary>
public class PayedOrderCommand : IApplicationEvent, IAsync
{
    /// <summary>
    ///     Ctor（供反序列化）
    /// </summary>
    public PayedOrderCommand()
    {
    }

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="orderId">订单号</param>
    public PayedOrderCommand(long orderId)
    {
        OrderId = orderId;
    }

    /// <summary>
    ///     订单号
    /// </summary>
    public long OrderId { get; set; }
}