using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

/// <summary>
/// 统一返回结果，Code 约定 200 为成功，其余为业务/系统错误码
/// </summary>
public sealed class Result<T> : IResultStatus
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int Code { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public T? Data { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Message { get; }

    /// <summary>系统异常错误编号（TraceId），用于检索日志</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ErrorId { get; }

    [JsonIgnore]
    public bool Succeeded => Code == 200;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Result(int code, T? data, string? message, string? errorId = null)
    {
        Code = code;
        Data = data;
        Message = message;
        ErrorId = errorId;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Ok(T data, string? message = null)
    {
        return new Result<T>(200, data, message);
    }

    /// <summary>
    /// 无业务数据的成功返回（不使用 Ok 重载，避免 T 为 string 时 Ok("x") 把数据当成消息）
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Success(string? message = null)
    {
        return new Result<T>(200, default, message);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Failure(int code, string message, string? errorId = null)
    {
        return new Result<T>(code, default, message, errorId);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Failure(string message)
    {
        return new Result<T>(500, default, message);
    }
}
