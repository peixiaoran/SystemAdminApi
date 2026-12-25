namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Dto
{
    /// <summary>
    /// 用户代理和兼任关系
    /// </summary>
    public class WorkflowHandoverRelationDto
    {
        /// <summary>
        /// 代理关系
        /// </summary>
        public List<WorkflowHandoverAgentDto> Agents { get; set; } = new();

        /// <summary>
        /// 兼任关系
        /// </summary>
        public List<WorkflowHandoverPartTimeDto> PartTimes { get; set; } = new();
    }

    /// <summary>
    /// 用户代理关系
    /// </summary>
    public class WorkflowHandoverAgentDto
    {
        /// <summary>
        /// 代理方向（Passive 本人被代理、Proactive 本人代理他人）
        /// </summary>
        public string Direction { get; set; } = string.Empty;

        /// <summary>
        /// 对方用户工号
        /// </summary>
        public string UserNo { get; set; } = string.Empty;

        /// <summary>
        /// 对方用户姓名
        /// </summary>
        public string UserName { get; set; } = string.Empty;

        /// <summary>
        /// 代理开始时间
        /// </summary>
        public DateTime StartTime { get; set; }

        /// <summary>
        /// 代理结束时间
        /// </summary>
        public DateTime EndTime { get; set; }
    }

    /// <summary>
    /// 用户兼任关系
    /// </summary>
    public class WorkflowHandoverPartTimeDto
    {
        /// <summary>
        /// 兼任部门名称
        /// </summary>
        public string DepartmentName { get; set; } = string.Empty;

        /// <summary>
        /// 兼任职级名称
        /// </summary>
        public string PositionName { get; set; } = string.Empty;

        /// <summary>
        /// 兼任开始时间
        /// </summary>
        public DateTime StartTime { get; set; }

        /// <summary>
        /// 兼任结束时间
        /// </summary>
        public DateTime EndTime { get; set; }
    }
}
