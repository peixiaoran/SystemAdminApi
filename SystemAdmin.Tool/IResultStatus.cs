/// <summary>
/// 统一返回结果的公共契约，供过滤器等基础设施读取状态码
/// </summary>
public interface IResultStatus
{
    int Code { get; }
}
