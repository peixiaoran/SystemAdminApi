namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Commands
{
    /// <summary>
    /// 审批人员交接提交参数
    /// </summary>
    public class WorkflowHandoverCommand
    {
        /// <summary>
        /// 原审批人员Id
        /// </summary>
        public string SourceUserId { get; set; } = string.Empty;

        /// <summary>
        /// 接手审批人员Id
        /// </summary>
        public string TargetUserId { get; set; } = string.Empty;

        /// <summary>
        /// 交接类型（Pending 当前待审、Assigned 指定人员）
        /// </summary>
        public string Kind { get; set; } = string.Empty;

        /// <summary>
        /// 预览交接总数，用于校验影响范围
        /// </summary>
        public int ExpectedCount { get; set; }
    }
}
