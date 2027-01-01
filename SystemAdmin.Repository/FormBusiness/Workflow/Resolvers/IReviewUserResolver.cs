using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 审批和流程预览共用的指派规则
    /// </summary>
    public interface IReviewUserResolver
    {
        Assignment Type { get; }

        /// <summary>
        /// 预览使用批量加载的配置，审批按步骤读取
        /// </summary>
        Task<ReviewTarget?> ResolveAsync(ApplyFormDetail form, WorkflowStepEntity step, FlowContext? context);
    }

    /// <summary>
    /// 审批人查询条件
    /// </summary>
    public abstract record ReviewTarget
    {
        /// <summary>
        /// 申请人组织链
        /// </summary>
        public sealed record Org(long ApplicantDepartmentId, long DepartmentLevelId, long PositionId) : ReviewTarget;

        /// <summary>
        /// 部门职级，适用于固定部门及自定义角色
        /// </summary>
        public sealed record Department(long DepartmentId, long PositionId, long? DepartmentLevelId = null) : ReviewTarget;

        /// <summary>
        /// 按优先顺序精确匹配职能部门
        /// </summary>
        public sealed record Function(List<long> Departments, long PositionId) : ReviewTarget;

        /// <summary>
        /// 点名人员及无人时的处理方式
        /// </summary>
        public sealed record Users(List<long> Ids, bool FallbackPerUser = false, bool PickOne = false) : ReviewTarget;
    }
}
