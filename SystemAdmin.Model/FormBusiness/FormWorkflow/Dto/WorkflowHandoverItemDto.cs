using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Dto
{
    /// <summary>
    /// 交接预览信息
    /// </summary>
    public class WorkflowHandoverItemDto
    {
        /// <summary>
        /// 表单Id（配置交接时为 0）
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long FormId { get; set; }

        /// <summary>
        /// 步骤Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long StepId { get; set; }

        /// <summary>
        /// 表单编号（配置交接时为空）
        /// </summary>
        public string FormNo { get; set; } = string.Empty;

        /// <summary>
        /// 表单类别名称
        /// </summary>
        public string FormTypeName { get; set; } = string.Empty;

        /// <summary>
        /// 步骤名称
        /// </summary>
        public string StepName { get; set; } = string.Empty;

        /// <summary>
        /// 审批方式（Review 单审、OrReview 或审、AndReview 会审）
        /// </summary>
        public string ReviewMode { get; set; } = string.Empty;

        /// <summary>
        /// 申请人姓名（指定人员交接时为空）
        /// </summary>
        public string ApplyUserName { get; set; } = string.Empty;

        /// <summary>
        /// 申请部门名称（指定人员交接时为空）
        /// </summary>
        public string ApplyUserDeptName { get; set; } = string.Empty;
    }
}
