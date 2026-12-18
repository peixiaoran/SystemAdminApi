using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Dto
{
    /// <summary>
    /// 邮件发送记录详情Dto
    /// </summary>
    public class EmailOutboxDetailDto
    {
        /// <summary>
        /// 邮件Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long EmailId { get; set; }

        /// <summary>
        /// 收件人（多个以 ; 分隔）
        /// </summary>
        public string ToAddress { get; set; } = string.Empty;

        /// <summary>
        /// 抄送（多个以 ; 分隔）
        /// </summary>
        public string? CcAddress { get; set; }

        /// <summary>
        /// 密送（多个以 ; 分隔）
        /// </summary>
        public string? BccAddress { get; set; }

        /// <summary>
        /// 主题
        /// </summary>
        public string Subject { get; set; } = string.Empty;

        /// <summary>
        /// 正文
        /// </summary>
        public string? Body { get; set; }

        /// <summary>
        /// 正文是否为 HTML
        /// </summary>
        public bool IsHtml { get; set; }

        /// <summary>
        /// 附件本地路径（多个以 ; 分隔）
        /// </summary>
        public string? Attachments { get; set; }

        /// <summary>
        /// 状态：Pending待发送 Sending发送中 Sent发送成功 Failed发送失败
        /// </summary>
        public string Status { get; set; } = string.Empty;

        /// <summary>
        /// 状态名称
        /// </summary>
        public string StatusName { get; set; } = string.Empty;

        /// <summary>
        /// 已重试次数
        /// </summary>
        public int RetryCount { get; set; }

        /// <summary>
        /// 下次重试时间
        /// </summary>
        public DateTime? NextRetryDate { get; set; }

        /// <summary>
        /// 失败原因
        /// </summary>
        public string? ErrorMessage { get; set; }

        /// <summary>
        /// 创建时间
        /// </summary>
        public DateTime CreatedDate { get; set; }

        /// <summary>
        /// 发送成功时间
        /// </summary>
        public DateTime? SentDate { get; set; }
    }
}
