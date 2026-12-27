using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Dto
{
    /// <summary>
    /// 流程步骤实体Dto
    /// </summary>
    public class WorkflowStepDto
    {
        /// <summary>
        /// 步骤Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long StepId { get; set; }

        /// <summary>
        /// 表单组别Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long FormGroupId { get; set; }

        /// <summary>
        /// 表单类别Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long FormTypeId { get; set; }

        /// <summary>
        /// 步骤名称（中文）
        /// </summary>
        public string StepNameCn { get; set; } = string.Empty;

        /// <summary>
        /// 步骤名称（英文）
        /// </summary>
        public string StepNameEn { get; set; } = string.Empty;

        /// <summary>
        /// 是否为开始步骤
        /// </summary>
        public int IsStartStep { get; set; }

        /// <summary>
        /// 步骤指派规则（依组织架构、指定部门用户级别、指定用户、自定义、加审）
        /// </summary>
        public string Assignment { get; set; } = string.Empty;

        /// <summary>
        /// 审批方式（单审、会审、或审）
        /// </summary>
        public string ReviewMode { get; set; } = string.Empty;

        /// <summary>
        /// 是否催签
        /// </summary>
        public int IsReminderEnabled { get; set; }

        /// <summary>
        /// 催签间隔分钟
        /// </summary>
        public int ReminderIntervalMinutes { get; set; }

        /// <summary>
        /// 排序
        /// </summary>
        public int SortOrder { get; set; }

        /// <summary>
        /// 审批步骤组织架构来源实体
        /// </summary>
        public WorkflowStepOrgDto workflowStepOrg { get; set; } = new WorkflowStepOrgDto();

        /// <summary>
        /// 步骤组织架构职能配置
        /// </summary>
        public WorkflowStepOrgFunctionDto? workflowStepOrgFunction { get; set; }

        /// <summary>
        /// 审批步骤组织架构来源实体
        /// </summary>
        public WorkflowStepDeptUserDto workflowStepDeptUser { get; set; } = new WorkflowStepDeptUserDto();

        /// <summary>
        /// 审批步骤指定用户来源实体
        /// </summary>
        public List<WorkflowStepUserDto> workflowStepUser { get; set; } = new List<WorkflowStepUserDto>();

        /// <summary>
        /// 审批步骤自定义来源实体
        /// </summary>
        public WorkflowStepCustomDto workflowStepCustom { get; set; } = new WorkflowStepCustomDto();

        /// <summary>
        /// 审批步骤加审规则实体
        /// </summary>
        public WorkflowStepAddReviewDto workflowStepAddReview { get; set; } = new WorkflowStepAddReviewDto();
    }
}
