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
        /// 预览交接总数，用于校验影响范围
        /// </summary>
        public int ExpectedCount { get; set; }

        /// <summary>
        /// 选中的交接项
        /// </summary>
        public List<WorkflowHandoverSelectedItem> Items { get; set; } = new();
    }

    /// <summary>
    /// 审批人员交接选中的交接项
    /// </summary>
    public class WorkflowHandoverSelectedItem
    {
        /// <summary>
        /// 表单Id
        /// </summary>
        public string FormId { get; set; } = string.Empty;

        /// <summary>
        /// 流程步骤Id
        /// </summary>
        public string StepId { get; set; } = string.Empty;
    }
}
