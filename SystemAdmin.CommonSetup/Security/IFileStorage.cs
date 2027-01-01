namespace SystemAdmin.CommonSetup.Security
{
    /// <summary>
    /// 文件存储
    /// </summary>
    public interface IFileStorage
    {
        /// <summary>
        /// 上传文件并返回对象路径
        /// </summary>
        Task<string> UploadFile(string objectName, Stream data, string contentType = "application/octet-stream");

        /// <summary>
        /// 下载为内存流
        /// </summary>
        Task<MemoryStream> DownloadFile(string objectName);

        /// <summary>
        /// 下载为字节数组
        /// </summary>
        Task<byte[]> DownloadBytesAsync(string objectName);

        /// <summary>
        /// 下载到本地文件
        /// </summary>
        Task DownloadToFileAsync(string objectName, string localFilePath);

        /// <summary>
        /// 删除文件
        /// </summary>
        Task DeleteFile(string objectName);

        /// <summary>
        /// 批量删除文件
        /// </summary>
        Task DeleteManyFile(IEnumerable<string> objectNames);
    }
}
