using System.Text.Json;
using Microsoft.Data.SqlClient;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Tool.AspNetCore;

namespace SystemAdmin.WebApi.Middleware
{
    /// <summary>
    /// 统一处理异常，隐藏系统错误细节并记录日志
    /// </summary>
    public sealed class GlobalExceptionMiddleware
    {
        private const string ErrorIdHeaderName = "X-Trace-Id";
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionMiddleware> _logger;
        private readonly IConfiguration _configuration;
        private readonly IHostEnvironment _environment;

        public GlobalExceptionMiddleware(
            RequestDelegate next,
            ILogger<GlobalExceptionMiddleware> logger,
            IConfiguration configuration,
            IHostEnvironment environment)
        {
            _next = next;
            _logger = logger;
            _configuration = configuration;
            _environment = environment;
        }

        public async Task InvokeAsync(HttpContext context, LocalizationService localization, CurrentUser currentUser)
        {
            try
            {
                await _next(context);

                // 处理路由等中间件返回的空错误响应。
                var response = context.Response;
                if (!response.HasStarted && response.StatusCode is >= 400 and < 500 and not (401 or 403 or 404))
                {
                    response.ContentLength = null;
                    await WriteResultAsync(context, Result<object>.Failure(localization.ReturnMsg("Common.OperationFailed"), ResultStatus.SystemError));
                }
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                _logger.LogWarning(
                    "Request aborted by client. TraceId={TraceId} Method={Method} Path={Path}",
                    context.TraceIdentifier, context.Request.Method, context.Request.Path);
            }
            catch (BusinessException ex)
            {
                if (context.Response.HasStarted)
                {
                    _logger.LogError(
                        ex,
                        "Business exception after response started. TraceId={TraceId} Method={Method} Path={Path} UserId={UserId}",
                        context.TraceIdentifier, context.Request.Method, context.Request.Path, currentUser.UserId);
                    throw;
                }

                _logger.LogWarning(
                    "Business exception. Status={Status} TraceId={TraceId} Method={Method} Path={Path} UserId={UserId} Message={Message}",
                    ex.Status, context.TraceIdentifier, context.Request.Method, context.Request.Path, currentUser.UserId, ex.Message);

                await WriteResultAsync(context, Result<object>.Failure(ex.Message, ex.Status));
            }
            catch (Exception ex)
            {
                if (context.Response.HasStarted)
                {
                    _logger.LogError(
                        ex,
                        "Unhandled exception after response started. TraceId={TraceId} Method={Method} Path={Path} UserId={UserId}",
                        context.TraceIdentifier, context.Request.Method, context.Request.Path, currentUser.UserId);
                    throw;
                }

                var traceId = context.TraceIdentifier;
                _logger.LogError(
                    ex,
                    "Unhandled exception. TraceId={TraceId} Method={Method} Path={Path} UserId={UserId}",
                    traceId, context.Request.Method, context.Request.Path, currentUser.UserId);

                var includeDetail = _environment.IsDevelopment()
                    && _configuration.GetValue<bool>("ErrorHandling:IncludeDetail");

                if (TryMapDatabaseException(ex, localization, out var mappedMessage))
                {
                    if (includeDetail)
                    {
                        mappedMessage = $"{mappedMessage} [{ex.GetType().Name}: {ex.Message}]";
                    }
                    await WriteResultAsync(context, Result<object>.Failure(mappedMessage, ResultStatus.SystemError, traceId));
                    return;
                }

                var message = localization.ReturnMsg("Common.SystemErrorWithCode", (object)traceId);
                if (includeDetail)
                {
                    message = $"{message} [{ex.GetType().Name}: {ex.Message}]";
                }

                await WriteResultAsync(context, Result<object>.Failure(message, ResultStatus.SystemError, traceId));
            }
        }

        private static async Task WriteResultAsync(HttpContext context, Result<object> result)
        {
            context.Response.StatusCode = ResultStatusFilter.MapStatusCode(result.Status);
            context.Response.ContentType = "application/json; charset=utf-8";
            if (!string.IsNullOrEmpty(result.ErrorId))
            {
                context.Response.Headers[ErrorIdHeaderName] = result.ErrorId;
            }
            await context.Response.WriteAsync(JsonSerializer.Serialize(result, JsonOptions), context.RequestAborted);
        }

        /// <summary>
        /// 将常见 SQL Server 约束错误映射为业务提示，无法识别时返回 false
        /// </summary>
        private static bool TryMapDatabaseException(Exception ex, LocalizationService localization, out string message)
        {
            message = string.Empty;

            var sqlException = FindSqlException(ex);
            if (sqlException is null)
            {
                return false;
            }

            var key = sqlException.Number switch
            {
                2601 or 2627 => "DuplicateData",          // 唯一索引/主键重复
                547 => "ForeignKeyConflict",              // 外键约束冲突
                2628 or 8152 => "DataTooLong",            // 字符串或二进制数据截断
                _ => null
            };
            if (key is null)
            {
                return false;
            }

            message = localization.ReturnMsg($"Common.{key}");
            return true;
        }

        private static SqlException? FindSqlException(Exception? ex)
        {
            while (ex is not null)
            {
                if (ex is SqlException sqlException)
                {
                    return sqlException;
                }
                if (ex is AggregateException aggregate)
                {
                    foreach (var inner in aggregate.InnerExceptions)
                    {
                        var found = FindSqlException(inner);
                        if (found is not null)
                        {
                            return found;
                        }
                    }
                }
                ex = ex.InnerException;
            }
            return null;
        }
    }
}
