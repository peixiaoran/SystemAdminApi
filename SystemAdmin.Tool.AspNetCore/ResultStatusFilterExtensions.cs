using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SystemAdmin.Tool.AspNetCore;

/// <summary>
/// 统一结果状态码过滤器注册扩展
/// </summary>
public static class ResultStatusFilterExtensions
{
    /// <summary>
    /// 注册统一结果状态码过滤器
    /// </summary>
    public static IMvcBuilder AddResultStatusFilter(this IMvcBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddMvcOptions(options => options.Filters.Add(new ResultStatusFilter()));
        return builder;
    }
}
