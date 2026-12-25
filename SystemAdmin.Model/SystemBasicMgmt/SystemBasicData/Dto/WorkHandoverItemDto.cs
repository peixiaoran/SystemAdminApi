namespace SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto
{
    /// <summary>
    /// 工作交接关系Dto
    /// </summary>
    public class WorkHandoverItemDto
    {
        /// <summary>
        /// 关系唯一标识
        /// </summary>
        public string Key { get; set; } = string.Empty;

        /// <summary>
        /// 关系类型（Agent 代理、PartTime 兼任）
        /// </summary>
        public string RelationType { get; set; } = string.Empty;

        /// <summary>
        /// 代理方向（Proactive 代理他人、Passive 被他人代理）
        /// </summary>
        public string Direction { get; set; } = string.Empty;

        /// <summary>
        /// 代理关系对方工号
        /// </summary>
        public string OtherUserNo { get; set; } = string.Empty;

        /// <summary>
        /// 代理关系对方姓名
        /// </summary>
        public string OtherUserName { get; set; } = string.Empty;

        /// <summary>
        /// 兼任部门名称
        /// </summary>
        public string DepartmentName { get; set; } = string.Empty;

        /// <summary>
        /// 兼任职级名称
        /// </summary>
        public string PositionName { get; set; } = string.Empty;

        /// <summary>
        /// 开始时间
        /// </summary>
        public DateTime StartTime { get; set; }

        /// <summary>
        /// 结束时间
        /// </summary>
        public DateTime EndTime { get; set; }
    }
}
