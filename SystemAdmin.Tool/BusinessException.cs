/// <summary>
/// 业务异常：中断流程并回滚事务，由全局中间件返回可读的业务错误
/// </summary>
public sealed class BusinessException : Exception
{
    public int Code { get; }

    public BusinessException(string message, int code = 400) : base(message)
    {
        Code = code;
    }

    public BusinessException(string message, int code, Exception? innerException) : base(message, innerException)
    {
        Code = code;
    }
}
