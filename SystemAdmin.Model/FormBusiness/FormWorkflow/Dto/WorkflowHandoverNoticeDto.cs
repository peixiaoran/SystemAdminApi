namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Dto
{
    /// <summary>
    /// 审批人员交接通知数据
    /// </summary>
    public class WorkflowHandoverNoticeDto
    {
        /// <summary>
        /// 交出人Id
        /// </summary>
        public long SourceUserId { get; set; }
        /// <summary>
        /// 接收人Id
        /// </summary>
        public long TargetUserId { get; set; }
        /// <summary>
        /// 操作人Id
        /// </summary>
        public long OperationUserId { get; set; }
        /// <summary>
        /// 交接时间
        /// </summary>
        public DateTime HandoverDate { get; set; }
        /// <summary>
        /// 影响数量
        /// </summary>
        public int AffectedCount { get; set; }
        /// <summary>
        /// 待审交接的表单步骤
        /// </summary>
        public List<WorkflowHandoverTaskKey> Tasks { get; set; } = new();
    }

    /// <summary>
    /// 待审交接表单步骤
    /// </summary>
    public class WorkflowHandoverTaskKey
    {
        /// <summary>
        /// 表单Id
        /// </summary>
        public long FormId { get; set; }
        /// <summary>
        /// 步骤Id
        /// </summary>
        public long StepId { get; set; }
    }
}
