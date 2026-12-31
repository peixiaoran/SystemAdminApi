using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Threading.RateLimiting;
using SystemAdmin.CommonSetup.Security;

namespace SystemAdmin.CommonSetup.DependencyInjection
{
    /// <summary>
    /// JWT 认证注册扩展
    /// </summary>
    public static class JwtExtensions
    {
        /// <summary>
        /// 注册 JWT 认证及用户服务，优先读取 Header 中的令牌
        /// </summary>
        public static IServiceCollection AddJwtSetup(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddHttpContextAccessor();
            services.Configure<JwtSettings>(configuration.GetSection("JwtSettings"));
            services.AddSingleton<JwtTokenService>();
            services.AddScoped<CurrentUser>();

            var rateLimits = configuration.GetSection("RateLimiting").Get<RateLimitOptions>() ?? new RateLimitOptions();

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = async (context, cancellationToken) =>
                {
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    {
                        context.HttpContext.Response.Headers.RetryAfter =
                            ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                    }
                    var localization = context.HttpContext.RequestServices.GetRequiredService<LocalizationService>();
                    var message = localization.ReturnMsg("SystemBasicMgmt.SystemAuth.SysUserOperateRateLimited");
                    context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                    await context.HttpContext.Response.WriteAsJsonAsync(
                        Result<object>.Failure(message, ResultStatus.TooFrequent), cancellationToken);
                };

                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                {
                    string? userId = context.User.Identity?.IsAuthenticated == true
                        ? context.User.FindFirst(CurrentUser.ClaimUserId)?.Value
                        : null;
                    string partitionKey = string.IsNullOrEmpty(userId)
                        ? $"ip:{GetClientIp(context)}"
                        : $"user:{userId}";
                    return RateLimitPartition.GetFixedWindowLimiter(partitionKey,
                        _ => CreateWindowOptions(rateLimits.Global));
                });

                options.AddPolicy("Login", context => RateLimitPartition.GetFixedWindowLimiter(
                    $"ip:{GetClientIp(context)}",
                    _ => CreateWindowOptions(rateLimits.Login)));

                options.AddPolicy("Unlock", context => RateLimitPartition.GetFixedWindowLimiter(
                    $"ip:{GetClientIp(context)}",
                    _ => CreateWindowOptions(rateLimits.Unlock)));
            });

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

            // 验签参数直接复用 JwtTokenService，避免在注册阶段重复解析密钥
            services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
                .Configure<JwtTokenService>((options, tokenService) =>
                {
                    options.RequireHttpsMetadata = true;
                    options.SaveToken = false;
                    options.TokenValidationParameters = tokenService.ValidationParameters;
                    options.Events = new JwtBearerEvents
                    {
                        OnMessageReceived = context =>
                        {
                            context.Token = ExtractToken(context.Request, tokenService.CookieName);
                            return Task.CompletedTask;
                        }
                    };
                });

            services.AddAuthorization();
            return services;
        }

        private static string? ExtractToken(HttpRequest request, string cookieName)
        {
            var authHeader = request.Headers.Authorization.ToString();
            if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                var token = authHeader["Bearer ".Length..].Trim();
                if (token.Length > 0) return token;
            }

            return request.Cookies.TryGetValue(cookieName, out var cookieToken) && !string.IsNullOrWhiteSpace(cookieToken)
                ? cookieToken
                : null;
        }

        private static FixedWindowRateLimiterOptions CreateWindowOptions(RateLimitRule rule) => new()
        {
            PermitLimit = Math.Max(1, rule.PermitLimit),
            Window = TimeSpan.FromSeconds(Math.Max(1, rule.WindowSeconds)),
            QueueLimit = 0
        };

        private static string GetClientIp(HttpContext context)
        {
            var address = context.Connection.RemoteIpAddress;
            if (address is null) return "unknown";
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            return address.ToString();
        }
    }
}
