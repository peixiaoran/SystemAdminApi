using SqlSugar;

namespace SystemAdmin.Model.HR.FormQuery.Queries;

public class GetLeaveCancelQueryPage : PageModel
{
    public string? FormNo { get; set; }
    public string? LeaveRequestNo { get; set; }
    public string? Applicant { get; set; }
    public string? DepartmentId { get; set; }
    public string? FormStatus { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}
