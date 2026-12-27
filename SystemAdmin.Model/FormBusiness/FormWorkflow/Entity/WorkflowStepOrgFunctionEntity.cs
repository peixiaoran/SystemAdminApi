using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Entity
{
    /// <summary>
    /// 步骤组织架构职能实体类
    /// </summary>
    [SugarTable("[Workflow].[WorkflowStepOrgFunction]")]
    public class WorkflowStepOrgFunctionEntity
    {
        /// <summary>
        /// 步骤Id
        /// </summary>
        [SugarColumn(IsPrimaryKey = true)]
        public long StepId { get; set; }

        /// <summary>
        /// 起始部门级别Id
        /// </summary>
        public long DepartmentLevelId { get; set; }

        /// <summary>
        /// 部门职能编码
        /// </summary>
        public string DepartmentFunctions { get; set; } = string.Empty;

        /// <summary>
        /// 审批职级Id
        /// </summary>
        public long PositionId { get; set; }

        /// <summary>
        /// 创建人
        /// </summary>
        public long CreatedBy { get; set; }

        /// <summary>
        /// 创建时间
        /// </summary>
        public DateTime CreatedDate { get; set; }
    }
}
