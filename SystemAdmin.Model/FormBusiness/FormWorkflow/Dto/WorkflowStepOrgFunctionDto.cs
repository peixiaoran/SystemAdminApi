using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Dto
{
    public class WorkflowStepOrgFunctionDto
    {
        [JsonConverter(typeof(LongToStringConverter))]
        public long DepartmentLevelId { get; set; }
        public string DepartmentFunctions { get; set; } = string.Empty;
        [JsonConverter(typeof(LongToStringConverter))]
        public long PositionId { get; set; }
    }
}
