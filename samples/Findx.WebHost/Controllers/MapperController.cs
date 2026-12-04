using System;
using System.ComponentModel;
using Findx.AspNetCore.Mvc;
using Findx.Data;
using Findx.Mapping;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Findx.WebHost.Controllers;

/// <summary>
///     实体映射
/// </summary>
[Route("api/mapper")]
[Description("映射服务"), Tags("映射服务")]
public class MapperController: ApiControllerBase
{

    /// <summary>
    ///     测试
    /// </summary>
    /// <param name="req"></param>
    /// <returns></returns>
    [HttpPost("test")]
    [Description("实体映射")]
    public CommonResult Test([FromBody] UserDto req)
    {
        var user = new User();
        user = req.MapTo(user);
        return CommonResult.Success(user);
    }
}

/// <summary>
///     用户实体
/// </summary>
public class User
{
    /// <summary>
    ///     主键
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    ///     名称
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    ///     生日
    /// </summary>
    public DateTime? Birthday { get; set; }
}

/// <summary>
///     用户入参
/// </summary>
public class UserDto
{
    /// <summary>
    ///     主键
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    ///     名称
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    ///     生日
    /// </summary>
    public DateTime? Birthday { get; set; }
}