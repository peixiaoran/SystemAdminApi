using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.HR.FormQuery.Dto;

public class LeaveQueryDto
{
    [JsonConverter(typeof(LongToStringConverter))]
    public long FormId { get; set; }

    [JsonConverter(typeof(LongToStringConverter))]
    public long FormTypeId { get; set; }

    public string FormNo { get; set; } = string.Empty;
    public string ViewPath { get; set; } = string.Empty;
    public string FormStatus { get; set; } = string.Empty;
    public string FormStatusName { get; set; } = string.Empty;
    public string ApplicantUserNo { get; set; } = string.Empty;
    public string ApplicantUserName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string? LeaveType { get; set; }
    public string? LeaveTypeName { get; set; }
    public string? LeaveReason { get; set; }
    public DateTime? StartDateTime { get; set; }
    public DateTime? EndDateTime { get; set; }
    public decimal? LeaveHours { get; set; }
    public DateOnly ApplicantDate { get; set; }
}
