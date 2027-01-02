using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace SystemAdmin.Tool.AspNetCore;

/// <summary>
/// 将服务端结果映射为 HTTP 状态码
/// </summary>
public sealed class ResultStatusFilter : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is ObjectResult { Value: IResultStatus result } response)
        {
            response.StatusCode = MapStatusCode(result.Status);
            return;
        }

        // MVC 参数绑定、模型验证和请求格式错误。
        if (context.Result is ObjectResult { Value: ProblemDetails problem }
            && problem.Status is >= 400 and not (401 or 403 or 404))
        {
            var message = (problem as ValidationProblemDetails)?.Errors.Values
                .SelectMany(errors => errors).FirstOrDefault() ?? problem.Title ?? "Invalid request";
            context.Result = new ObjectResult(Result<object>.Failure(message, ResultStatus.SystemError))
            {
                StatusCode = StatusCodes.Status500InternalServerError
            };
        }
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }

    public static int MapStatusCode(ResultStatus status) => status switch
    {
        ResultStatus.Success => StatusCodes.Status200OK,
        ResultStatus.Unauthorized => StatusCodes.Status401Unauthorized,
        ResultStatus.Forbidden => StatusCodes.Status403Forbidden,
        ResultStatus.TooFrequent => StatusCodes.Status429TooManyRequests,
        // 550–552、554–556 为项目自定义业务状态。
        ResultStatus.BusinessFailure => 550,
        ResultStatus.Conflict => 551,
        ResultStatus.AccountLocked => 552,
        ResultStatus.FormViewDenied => 554,
        ResultStatus.FormReviewDenied => 555,
        ResultStatus.FormVerifyDenied => 556,
        _ => StatusCodes.Status500InternalServerError
    };
}
