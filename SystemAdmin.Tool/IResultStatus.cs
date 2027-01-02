/// <summary>
/// 结果类型，仅在服务端使用
/// </summary>
public enum ResultStatus
{
    SystemError,
    Success,
    Unauthorized,
    Forbidden,
    BusinessFailure,
    Conflict,
    AccountLocked,
    TooFrequent,
    FormViewDenied,
    FormReviewDenied,
    FormVerifyDenied
}

/// <summary>
/// 供 HTTP 过滤器读取结果类型
/// </summary>
public interface IResultStatus
{
    ResultStatus Status { get; }
}
