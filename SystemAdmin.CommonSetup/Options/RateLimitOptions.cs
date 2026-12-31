namespace SystemAdmin.CommonSetup.Security
{
    /// <summary>
    /// 限流配置
    /// </summary>
    public class RateLimitOptions
    {
        /// <summary>
        /// 全局策略：已登录按用户、未登录按 IP
        /// </summary>
        public RateLimitRule Global { get; set; } = new() { PermitLimit = 300, WindowSeconds = 60 };

        /// <summary>
        /// 登录策略：按 IP
        /// </summary>
        public RateLimitRule Login { get; set; } = new() { PermitLimit = 20, WindowSeconds = 60 };

        /// <summary>
        /// 账号解锁策略：按 IP
        /// </summary>
        public RateLimitRule Unlock { get; set; } = new() { PermitLimit = 20, WindowSeconds = 300 };
    }

    /// <summary>
    /// 固定窗口限流规则
    /// </summary>
    public class RateLimitRule
    {
        /// <summary>
        /// 窗口内最大请求数
        /// </summary>
        public int PermitLimit { get; set; }

        /// <summary>
        /// 窗口时长（秒）
        /// </summary>
        public int WindowSeconds { get; set; }
    }
}
