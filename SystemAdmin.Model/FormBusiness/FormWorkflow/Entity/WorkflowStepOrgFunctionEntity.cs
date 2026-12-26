using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Entity
{
    /// <summary>组织架构职能指派的目标级别、部门职能和审批职级。</summary>
    [SugarTable("[Workflow].[WorkflowStepOrgFunction]")]
    public class WorkflowStepOrgFunctionEntity
    {
        [SugarColumn(IsPrimaryKey = true)]
        public long StepId { get; set; }
        public long DepartmentLevelId { get; set; }
        public string DepartmentFunctions { get; set; } = string.Empty;
        public long PositionId { get; set; }
        public long CreatedBy { get; set; }
        public DateTime CreatedDate { get; set; }
    }
}
