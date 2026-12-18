using SqlSugar;

namespace SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Queries
{
    /// <summary>
    /// 查询邮件发送记录分页请求参数
    /// </summary>
    public class GetEmailOutboxPage : PageModel
    {
        /// <summary>
        /// 收件人/抄送（模糊匹配）
        /// </summary>
        public string ToAddress { get; set; } = string.Empty;

        /// <summary>
        /// 主题
        /// </summary>
        public string Subject { get; set; } = string.Empty;

        /// <summary>
        /// 状态：Pending待发送 Sending发送中 Sent发送成功 Failed发送失败
        /// </summary>
        public string? Status { get; set; }

        /// <summary>
        /// 创建开始时间
        /// </summary>
        public DateTime? StartTime { get; set; }

        /// <summary>
        /// 创建结束时间
        /// </summary>
        public DateTime? EndTime { get; set; }
    }
}
