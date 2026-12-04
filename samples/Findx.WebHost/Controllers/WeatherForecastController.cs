using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using Findx.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Findx.WebHost.Controllers;

/// <summary>
///     天气预报示例控制器
/// </summary>
[ApiController]
[Route("[controller]")]
[Description("天气预报示例")]
public class WeatherForecastController : ControllerBase
{
    private static readonly string[] Summaries =
    {
        "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
    };

    private readonly ILogger<WeatherForecastController> _logger;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="logger">日志</param>
    public WeatherForecastController(ILogger<WeatherForecastController> logger)
    {
        _logger = logger;
    }

    /// <summary>
    ///     获取未来五天的天气预报
    /// </summary>
    /// <returns>天气预报列表</returns>
    [HttpGet]
    [AntiDuplicateRequest]
    [Description("获取天气预报数据")]
    public IEnumerable<WeatherForecast> Get()
    {
        var rng = new Random();
        return Enumerable.Range(1, 5).Select(index => new WeatherForecast
        {
            Date = DateTime.Now.AddDays(index),
            TemperatureC = rng.Next(-20, 55),
            Summary = Summaries[rng.Next(Summaries.Length)]
        });
    }
}