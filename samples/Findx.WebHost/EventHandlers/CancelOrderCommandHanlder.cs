using System.Threading;
using System.Threading.Tasks;
using Findx.DependencyInjection;
using Findx.Messaging;

namespace Findx.WebHost.EventHandlers;

/// <summary>
///     取消订单命令处理器
/// </summary>
public class CancelOrderCommandHanlder : IMessageHandler<CancelOrderCommand, string>, ITransientDependency
{
    /// <summary>
    ///     处理取消订单命令
    /// </summary>
    /// <param name="request">取消订单命令</param>
    /// <param name="cancellationToken"></param>
    /// <returns>订单号</returns>
    public Task<string> HandleAsync(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        return Task.FromResult(request.OrderId);
    }
}