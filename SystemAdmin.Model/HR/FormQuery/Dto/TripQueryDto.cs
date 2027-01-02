using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.HR.FormQuery.Dto;

public class TripQueryDto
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
    public string? DepartureSite { get; set; }
    public string? DepartureSiteName { get; set; }
    public string? DestinationSite { get; set; }
    public string? DestinationSiteName { get; set; }
    public string? TripReason { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public decimal? Days { get; set; }
    public DateOnly ApplicantDate { get; set; }
}
