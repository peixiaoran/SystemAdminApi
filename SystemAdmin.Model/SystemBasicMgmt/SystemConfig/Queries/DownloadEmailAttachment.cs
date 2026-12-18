namespace SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Queries
{
    /// <summary>
    /// 下载邮件附件请求参数
    /// </summary>
    public class DownloadEmailAttachment
    {
        /// <summary>
        /// 邮件Id
        /// </summary>
        public string EmailId { get; set; } = string.Empty;

        /// <summary>
        /// 附件 Minio 对象路径（详情接口 Attachments 中拆分出的单个路径）
        /// </summary>
        public string AttachmentPath { get; set; } = string.Empty;
    }
}
