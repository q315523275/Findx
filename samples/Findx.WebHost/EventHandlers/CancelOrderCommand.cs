using Findx.Messaging;

namespace Findx.WebHost.EventHandlers;

/// <summary>
///     取消订单命令
/// </summary>
public class CancelOrderCommand : IMessageRequest<string>
{
    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="orderId">订单号</param>
    public CancelOrderCommand(string orderId)
    {
        OrderId = orderId;
    }

    /// <summary>
    ///     订单号
    /// </summary>
    public string OrderId { set; get; }
}