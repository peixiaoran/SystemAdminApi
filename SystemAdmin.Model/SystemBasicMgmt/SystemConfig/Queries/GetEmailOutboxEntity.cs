namespace SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Queries
{
    /// <summary>
    /// 查询邮件发送记录详情请求参数
    /// </summary>
    public class GetEmailOutboxEntity
    {
        /// <summary>
        /// 邮件Id
        /// </summary>
        public string EmailId { get; set; } = string.Empty;
    }
}
