using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Dto
{
    /// <summary>
    /// 步骤组织架构职能Dto
    /// </summary>
    public class WorkflowStepOrgFunctionDto
    {
        /// <summary>
        /// 起始部门级别Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long DepartmentLevelId { get; set; }

        /// <summary>
        /// 部门职能编码
        /// </summary>
        public string DepartmentFunctions { get; set; } = string.Empty;

        /// <summary>
        /// 审批职级Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long PositionId { get; set; }
    }
}
