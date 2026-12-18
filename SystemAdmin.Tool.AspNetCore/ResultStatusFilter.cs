using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace SystemAdmin.Tool.AspNetCore;

/// <summary>
/// 将 Result&lt;T&gt; / ResultPaged&lt;T&gt; 的 Code 映射为 HTTP 状态码，
/// 控制器直接返回结果对象即可，无需逐个判断 Code 再转 StatusCode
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
