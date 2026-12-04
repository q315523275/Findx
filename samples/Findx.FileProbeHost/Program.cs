using System.Text.Json;
using System.Text.Json.Serialization;
using Findx.AspNetCore.Extensions;
using Findx.AspNetCore.Mvc.Filters;
using Findx.Extensions;
using Findx.Serialization;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.ReplacePlaceholders();

builder.Services.AddFindx().AddModules();
builder.Services.AddCorsAccessor();

builder.Services.AddControllers()
    .AddMvcFilter<FindxGlobalAttribute>()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.JsonSerializerOptions.Converters.Add(new DateTimeJsonConverter());
        options.JsonSerializerOptions.Converters.Add(new DateTimeNullableJsonConverter());
        options.JsonSerializerOptions.Converters.Add(new LongStringJsonConverter());
    });

var app = builder.Build();
app.UseCorrelationId().UseJsonExceptionHandler().UseCorsAccessor();
app.UseRouting();
app.UseFindx();
app.UseEndpointsWithAreaRoute();

app.Run();
