using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;

namespace SystemAdmin.Model.HR.Reports.Dto;

public class LeaveDto
{
    public LeaveSummaryDto Summary { get; set; } = new();
    public List<LeaveTypeStatisticDto> ByLeaveType { get; set; } = [];
    public List<LeaveDepartmentStatisticDto> ByDepartment { get; set; } = [];
    public List<LeaveMonthlyStatisticDto> ByMonth { get; set; } = [];
}

public class LeaveSummaryDto
{
    public int ApprovedFormCount { get; set; }
    public decimal TotalLeaveHours { get; set; }
    public int LeaveUserCount { get; set; }
    public decimal TotalRenderHours { get; set; }
    public decimal TotalUsedHours { get; set; }
    public decimal UsageRate { get; set; }
}

public class LeaveTypeStatisticDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int FormCount { get; set; }
    public decimal LeaveHours { get; set; }
    public decimal RenderHours { get; set; }
    public decimal UsedHours { get; set; }
    public decimal UsageRate { get; set; }
}

public class LeaveDepartmentStatisticDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int FormCount { get; set; }
    public decimal LeaveHours { get; set; }
    public decimal RenderHours { get; set; }
    public decimal UsedHours { get; set; }
    public decimal UsageRate { get; set; }
}

public class LeaveMonthlyStatisticDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int FormCount { get; set; }
    public decimal LeaveHours { get; set; }
}

public class LeaveFilterDto
{
    public List<StructureDistributionItemDto> Sites { get; set; } = [];
    public List<DepartmentDropDto> Departments { get; set; } = [];
    public List<int> Years { get; set; } = [];
    public int DefaultYear { get; set; }
}

public class LeaveRequestRowDto
{
    public long FormId { get; set; }
    public string FormStatus { get; set; } = string.Empty;
    public long ApplicantUserId { get; set; }
    public long DepartmentId { get; set; }
    public string? LeaveType { get; set; }
    public DateTime? StartDateTime { get; set; }
    public DateTime? EndDateTime { get; set; }
    public decimal? LeaveHours { get; set; }
}

public class LeaveCancellationRowDto
{
    public long? LeaveRequestId { get; set; }
    public DateTime? StartDateTime { get; set; }
    public DateTime? EndDateTime { get; set; }
}

public class LeaveBalanceRowDto
{
    public long UserId { get; set; }
    public long DepartmentId { get; set; }
    public string? DepartmentNameCn { get; set; }
    public string? DepartmentNameEn { get; set; }
    public string LeaveType { get; set; } = string.Empty;
    public decimal RenderHours { get; set; }
    public decimal RemainingHours { get; set; }
}
