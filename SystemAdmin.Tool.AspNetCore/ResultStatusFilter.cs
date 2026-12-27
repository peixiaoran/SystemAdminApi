using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace SystemAdmin.Tool.AspNetCore;

/// <summary>
/// 将统一返回结果的 Code 映射为 HTTP 状态码
/// </summary>
public sealed class ResultStatusFilter : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is ObjectResult { StatusCode: null, Value: IResultStatus result } objectResult)
        {
            objectResult.StatusCode = MapStatusCode(result.Code);
        }
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }

    public static int MapStatusCode(int code)
    {
        if (code == StatusCodes.Status200OK)
        {
            return StatusCodes.Status200OK;
        }
        return code is >= 400 and <= 599 ? code : StatusCodes.Status500InternalServerError;
    }
}
