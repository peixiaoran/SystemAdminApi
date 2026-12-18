namespace SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Dto
{
    /// <summary>
    /// 邮件发送状态下拉Dto
    /// </summary>
    public class EmailOutboxStatusDropDto
    {
        /// <summary>
        /// 状态编码
        /// </summary>
        public string Status { get; set; } = string.Empty;

        /// <summary>
        /// 状态名称
        /// </summary>
        public string StatusName { get; set; } = string.Empty;
    }
}
