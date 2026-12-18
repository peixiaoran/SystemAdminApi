namespace SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Dto
{
    /// <summary>
    /// 邮件附件文件Dto
    /// </summary>
    public class EmailAttachmentFileDto
    {
        /// <summary>
        /// 文件字节内容
        /// </summary>
        public byte[] FileBytes { get; set; } = Array.Empty<byte>();

        /// <summary>
        /// 文件名
        /// </summary>
        public string FileName { get; set; } = string.Empty;
    }
}
