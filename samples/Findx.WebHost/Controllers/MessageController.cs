using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Findx.AspNetCore.Mvc;
using Findx.Messaging;
using Findx.Utilities;
using Findx.WebHost.EventHandlers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Findx.WebHost.Controllers;

/// <summary>
///     进程消息服务
/// </summary>
[Route("api/message")]
[Description("进程消息服务"), Tags("进程消息服务")]
public class MessageController : ApiControllerBase
{
    /// <summary>
    ///     消息发送(CQRS)示例接口
    /// </summary>
    /// <param name="dispatcher"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("request")]
    [Description("消息发送CQRS")]
    public async Task<string> MessageSend([FromServices] IMessageBroker dispatcher, CancellationToken cancellationToken)
    {
        var orderId = SnowflakeIdUtility.Default().NextId();
        var res = await dispatcher.SendRequestAsync(new CancelOrderCommand(orderId.ToString()), cancellationToken);
        return $"orderId:{orderId},result:{res}";
    }

    /// <summary>
    ///     消息通知示例接口
    /// </summary>
    /// <param name="context"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("notify")]
    [Description("消息通知")]
    public async Task<string> MessageNotify([FromServices] IMessageBroker context, CancellationToken cancellationToken)
    {
        await context.PublishAsync(new PayedOrderCommand(SnowflakeIdUtility.Default().NextId()), cancellationToken);
        return "ok";
    }
}