namespace SystemAdmin.CommonSetup.Security
{
    /// <summary>
    /// 待发送邮件队列
    /// </summary>
    public interface IEmailQueue
    {
        /// <summary>
        /// 在当前事务中写入一封邮件
        /// </summary>
        Task EnqueueAsync(EmailMessage message);

        /// <summary>
        /// 在当前事务中批量写入邮件
        /// </summary>
        Task EnqueueAsync(IEnumerable<EmailMessage> messages);
    }
}
