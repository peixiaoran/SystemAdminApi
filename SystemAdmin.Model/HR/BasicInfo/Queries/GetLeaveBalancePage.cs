using SqlSugar;

namespace SystemAdmin.Model.HR.BasicInfo.Queries;

public class GetLeaveBalancePage : PageModel
{
    public int? Year { get; set; }
    public string? LeaveType { get; set; }
    public string? UserNo { get; set; }
    public string? UserName { get; set; }
}
