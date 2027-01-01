namespace SystemAdmin.Model.HR.Reports.Queries;

public class GetLeaveQuery
{
    public string? Site { get; set; }
    public string? DepartmentId { get; set; }
    public int? Year { get; set; }
}
