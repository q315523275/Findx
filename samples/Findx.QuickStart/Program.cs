using Findx.AspNetCore.Extensions;
using Findx.Extensions;

var builder = WebApplication.CreateBuilder(args);

// 一行注册：扫描程序集内的全部 Findx 模块，按 ModuleLevel + Order 排序，依赖自动带入
builder.Services.AddFindx().AddModules();
builder.Services.AddControllers();

var app = builder.Build();

// 统一异常结构、模块生命周期、按 Area 约定生成路由
app.UseJsonExceptionHandler();
app.UseRouting();
app.UseFindx();
app.UseEndpointsWithAreaRoute();

app.Run();
