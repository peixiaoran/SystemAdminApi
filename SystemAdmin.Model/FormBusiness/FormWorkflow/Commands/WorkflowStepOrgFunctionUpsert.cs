namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Commands
{
    /// <summary>
    /// 步骤组织架构职能新增/修改类
    /// </summary>
    public class WorkflowStepOrgFunctionUpsert
    {
        /// <summary>
        /// 起始部门级别Id
        /// </summary>
        public string DepartmentLevelId { get; set; } = string.Empty;

        /// <summary>
        /// 部门职能编码
        /// </summary>
        public string DepartmentFunctions { get; set; } = string.Empty;

        /// <summary>
        /// 审批职级Id
        /// </summary>
        public string PositionId { get; set; } = string.Empty;
    }
}
