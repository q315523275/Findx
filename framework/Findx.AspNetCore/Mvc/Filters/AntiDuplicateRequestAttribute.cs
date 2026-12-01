using System;
using System.Threading.Tasks;
using Findx.AspNetCore.Events;
using Findx.AspNetCore.Extensions;
using Findx.Common;
using Findx.Data;
using Findx.Events;
using Findx.Extensions;
using Findx.Locks;
using Findx.Security;
using Findx.Utilities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace Findx.AspNetCore.Mvc.Filters;

/// <summary>
///     防止重复提交过滤器
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public class AntiDuplicateRequestAttribute : ActionFilterAttribute
{
    /// <summary>
    ///     业务标识
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    ///     是否分布式
    /// </summary>
    public bool IsDistributed { set; get; } = false;

    /// <summary>
    ///     再次提交时间间隔
    /// </summary>
    public string Interval { get; set; } = "30s";

    /// <summary>
    ///     锁类型
    /// </summary>
    public LockType Type { get; set; } = LockType.User;

    /// <summary>
    ///     执行
    /// </summary>
    /// <param name="context"></param>
    /// <param name="next"></param>
    /// <returns></returns>
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Check.NotNull(context, nameof(context));

        var redLock = GetLock(context);
        var key = GetLockKey(context);
        var expire = TimeSpanUtility.ToTimeSpan(Interval);

        var getLock = await redLock.AcquireAsync(key, new LockOptions { LeaseTime = expire, AutoRenew = true });
        if (getLock.IsLocked())
        {
            try
            {
                await next();
            }
            finally
            {
                await getLock.ReleaseAsync();
            }
        }
        else
        {
            var provider = context.HttpContext.RequestServices;
            // 触发统计计算
            var eventBus = provider.GetService<IEventBus>();
            var eventData = new DuplicateRequestedEvent
            {
                LockType = Type, 
                LockKey = key, 
                TriggerTime = DateTime.Now,
                ClientIpAddress = context.HttpContext.GetClientIp(), 
                UserAgent = context.HttpContext.Request.GetUserAgentString()
            };
            if (eventBus != null)
                await eventBus.PublishAsync(eventData, context.HttpContext.RequestAborted);
            
            context.Result = new JsonResult(CommonResult.Fail("4019", "重复提交,请稍后再试"));
        }
    }


    /// <summary>
    ///     获取锁服务
    /// </summary>
    /// <param name="context"></param>
    /// <returns></returns>
    private ILock GetLock(ActionContext context)
    {
        var provider = context.HttpContext.RequestServices;
        return IsDistributed ? provider.GetRequiredService<ILock>("DistributedLock.Redis") : provider.GetRequiredService<ILock>("LocalLock");
    }

    /// <summary>
    ///     获取锁资源key
    /// </summary>
    /// <param name="context"></param>
    /// <returns></returns>
    private string GetLockKey(ActionContext context)
    {
        var currentUser = context.HttpContext.RequestServices.GetCurrentUser();

        var userId = string.Empty;

        if (currentUser.Identity != null && Type == LockType.User && currentUser.Identity.IsAuthenticated)
        {
            userId = $"{currentUser.Identity.GetUserId()}_";
        }
        else
        {
            userId = Type switch
            {
                LockType.Ip => $"{context.HttpContext.GetClientIp()}_",
                //  未认证用户回退到 IP 维度，避免空 key 导致所有匿名请求共享同一把锁
                LockType.User => $"anon_{context.HttpContext.GetClientIp()}_",
                _ => userId
            };
        }

        return Key.IsNullOrWhiteSpace() ? $"ADR:{userId}{context.HttpContext.Request.Path}{context.HttpContext.Request.QueryString}" : $"ADR:{userId}{Key}";
    }
}

/// <summary>
///     锁类型
/// </summary>
public enum LockType
{
    /// <summary>
    ///     用户级别锁,同一用户只能同时发起一个请求
    /// </summary>
    User = 0,

    /// <summary>
    ///     用户级别锁,同一IP只能同时发起一个请求
    /// </summary>
    Ip = 1,

    /// <summary>
    ///     全局锁，该操作同时只有一个用户请求被执行
    /// </summary>
    Global = 2
}