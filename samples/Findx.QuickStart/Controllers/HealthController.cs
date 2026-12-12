using Findx.Data;
using Microsoft.AspNetCore.Mvc;

namespace Findx.QuickStart.Controllers;

/// <summary>
///     最小健康检查：验证发布版包能完成装配，并统一走 CommonResult 返回结构
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public CommonResult<object> Get()
    {
        return CommonResult.Success<object>(new
        {
            framework = "Findx",
            message = "发布版 NuGet 包装配成功",
            serverTime = DateTimeOffset.Now
        });
    }
}
