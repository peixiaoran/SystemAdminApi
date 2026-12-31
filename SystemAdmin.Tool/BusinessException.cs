/// <summary>
/// 业务异常：中断流程并回滚事务，由全局中间件返回可读的业务错误
/// </summary>
public sealed class BusinessException : Exception
{
    public ResultStatus Status { get; }

    public BusinessException(string message, ResultStatus status = ResultStatus.BusinessFailure, Exception? innerException = null)
        : base(message, innerException)
    {
        Status = status;
    }
}
