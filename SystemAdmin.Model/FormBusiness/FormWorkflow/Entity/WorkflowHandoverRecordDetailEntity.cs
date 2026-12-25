using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Entity
{
    /// <summary>
    /// 审批人员交接记录明细实体类
    /// </summary>
    [SugarTable("[Workflow].[WorkflowHandoverRecordDetail]")]
    public class WorkflowHandoverRecordDetailEntity
    {
        /// <summary>
        /// 交接记录Id
        /// </summary>
        public long HandoverRecordId { get; set; }

        /// <summary>
        /// 表单Id（指定人员交接时为 0）
        /// </summary>
        public long FormId { get; set; }

        /// <summary>
        /// 流程步骤Id
        /// </summary>
        public long StepId { get; set; }

        /// <summary>
        /// 表单编号（指定人员交接时为空）
        /// </summary>
        public string FormNo { get; set; } = string.Empty;

        /// <summary>
        /// 表单类别名称（中文）
        /// </summary>
        public string FormTypeNameCn { get; set; } = string.Empty;

        /// <summary>
        /// 表单类别名称（英文）
        /// </summary>
        public string FormTypeNameEn { get; set; } = string.Empty;

        /// <summary>
        /// 流程步骤名称（中文）
        /// </summary>
        public string StepNameCn { get; set; } = string.Empty;

        /// <summary>
        /// 流程步骤名称（英文）
        /// </summary>
        public string StepNameEn { get; set; } = string.Empty;

        /// <summary>
        /// 审批方式（Review 单审、OrReview 或审、AndReview 会审）
        /// </summary>
        public string ReviewMode { get; set; } = string.Empty;

        /// <summary>
        /// 申请人姓名（中文）
        /// </summary>
        public string ApplyUserNameCn { get; set; } = string.Empty;

        /// <summary>
        /// 申请人姓名（英文）
        /// </summary>
        public string ApplyUserNameEn { get; set; } = string.Empty;

        /// <summary>
        /// 申请部门名称（中文）
        /// </summary>
        public string ApplyUserDeptNameCn { get; set; } = string.Empty;

        /// <summary>
        /// 申请部门名称（英文）
        /// </summary>
        public string ApplyUserDeptNameEn { get; set; } = string.Empty;
    }
}
