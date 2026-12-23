namespace SystemAdmin.Model.SystemBasicMgmt.UserSettings.Commands
{
    /// <summary>
    /// 用户兼任修改/删除类
    /// </summary>
    public class UserPartTimeUpdateDel
    {
        /// <summary>
        /// 用户Id（老）
        /// </summary>
        public string Old_UserId { get; set; } = string.Empty;

        /// <summary>
        /// 兼任部门Id（老）
        /// </summary>
        public string Old_PartTimeDeptId { get; set; } = string.Empty;

        /// <summary>
        /// 兼任职级Id（老）
        /// </summary>
        public string Old_PartTimePositionId { get; set; } = string.Empty;

        /// <summary>
        /// 用户Id
        /// </summary>
        public string UserId { get; set; } = string.Empty;

        /// <summary>
        /// 兼任部门Id
        /// </summary>
        public string PartTimeDeptId { get; set; } = string.Empty;

        /// <summary>
        /// 兼任职级Id
        /// </summary>
        public string PartTimePositionId { get; set; } = string.Empty;

        /// <summary>
        /// 开始时间
        /// </summary>
        public DateTime? StartTime { get; set; }

        /// <summary>
        /// 结束时间
        /// </summary>
        public DateTime? EndTime { get; set; }
    }
}
