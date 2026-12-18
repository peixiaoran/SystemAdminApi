using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SystemAdmin.Tool.AspNetCore;

public static class ResultStatusFilterExtensions
{
    /// <summary>
    /// 注册统一结果状态码过滤器，用法：services.AddControllers().AddResultStatusFilter()
    /// </summary>
    public static IMvcBuilder AddResultStatusFilter(this IMvcBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddMvcOptions(options => options.Filters.Add(new ResultStatusFilter()));
        return builder;
    }
}
