using System;
using Findx.AspNetCore.Mvc;
using Findx.Data;
using Findx.Expressions;

namespace Findx.WebHost.Model;

/// <summary>
///     新闻分页查询入参
/// </summary>
public class QueryNewsDto: PageBase
{
    /// <summary>
    ///     标题（包含匹配）
    /// </summary>
    [QueryField(FilterOperate = FilterOperate.Contains)]
    public string Title { set; get; }
    
    /// <summary>
    ///     作者（精确匹配）
    /// </summary>
    [QueryField(FilterOperate = FilterOperate.Equal, Name = "Author")]
    public string Author { set; get; }
    
    /// <summary>
    ///     状态（精确匹配）
    /// </summary>
    [QueryField(FilterOperate = FilterOperate.Equal)]
    public int? Status  { set; get; }
    
    /// <summary>
    ///     创建时间
    /// </summary>
    [QueryField(FilterOperate = FilterOperate.Equal)]
    public DateTime? CreatedTime { get; set; }
}