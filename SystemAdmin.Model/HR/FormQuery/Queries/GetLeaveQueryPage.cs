using SqlSugar;

namespace SystemAdmin.Model.HR.FormQuery.Queries;

public class GetLeaveQueryPage : PageModel
{
    public string? FormNo { get; set; }
    public string? Applicant { get; set; }
    public string? DepartmentId { get; set; }
    public string? LeaveType { get; set; }
    public string? FormStatus { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}
