namespace SystemAdmin.CommonSetup.Security
{
    /// <summary>
    /// 文件上传配置
    /// </summary>
    public class FileUploadOptions
    {
        /// <summary>
        /// 文件大小上限（MB）
        /// </summary>
        public int MaxSizeMB { get; set; }

        /// <summary>
        /// 允许的扩展名
        /// </summary>
        public string[] AllowExtensions { get; set; } = {
            ".xls", ".xlsx", ".xlsm", ".csv",
            ".pdf", ".doc", ".docx", ".txt",
            ".ppt", ".pptx",
            ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp",
            ".zip", ".rar", ".7z"
        };
    }
}
