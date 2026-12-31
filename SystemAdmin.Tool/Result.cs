using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

/// <summary>
/// 统一返回结果
/// </summary>
public sealed class Result<T> : IResultStatus
{
    [JsonIgnore]
    public ResultStatus Status { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public T? Data { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Message { get; }

    /// <summary>
    /// 系统异常错误编号（TraceId），用于检索日志
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ErrorId { get; }

    [JsonIgnore]
    public bool Succeeded => Status == ResultStatus.Success;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Result(ResultStatus status, T? data, string? message, string? errorId = null)
    {
        Status = status;
        Data = data;
        Message = message;
        ErrorId = errorId;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Ok(T data, string? message = null)
    {
        return new Result<T>(ResultStatus.Success, data, message);
    }

    /// <summary>
    /// 返回无业务数据的成功结果
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Success(string? message = null)
    {
        return new Result<T>(ResultStatus.Success, default, message);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Failure(string message, ResultStatus status = ResultStatus.BusinessFailure, string? errorId = null)
    {
        return new Result<T>(status, default, message, errorId);
    }
}
