using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;

namespace SystemAdmin.Model.HR.Reports.Dto;

public class StructureDto
{
    public StructureSummaryDto Summary { get; set; } = new();
    public List<StructureDistributionItemDto> BySite { get; set; } = [];
    public List<StructureDistributionItemDto> ByDepartment { get; set; } = [];
    public List<StructureDistributionItemDto> ByPosition { get; set; } = [];
    public List<StructureDistributionItemDto> ByLabor { get; set; } = [];
    public List<StructureDistributionItemDto> ByNationality { get; set; } = [];
    public List<StructureDistributionItemDto> ByTenure { get; set; } = [];
    public List<PartTimeAssignmentDto> PartTimeUsers { get; set; } = [];
}

public class StructureSummaryDto
{
    public int TotalCount { get; set; }
    public int MaleCount { get; set; }
    public int FemaleCount { get; set; }
    public int UnknownGenderCount { get; set; }
    public int PartTimeCount { get; set; }
    public decimal AverageTenureYears { get; set; }
}

public class StructureDistributionItemDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class PartTimeAssignmentDto
{
    public string UserNo { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string PartTimeDepartmentName { get; set; } = string.Empty;
    public string PartTimePositionName { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
}

public class StructureFilterDto
{
    public List<StructureDistributionItemDto> Sites { get; set; } = [];
    public List<DepartmentDropDto> Departments { get; set; } = [];
}

public class StructureUserDto
{
    public long UserId { get; set; }
    public string UserNo { get; set; } = string.Empty;
    public string UserNameCn { get; set; } = string.Empty;
    public string UserNameEn { get; set; } = string.Empty;
    public long DepartmentId { get; set; }
    public string DepartmentNameCn { get; set; } = string.Empty;
    public string DepartmentNameEn { get; set; } = string.Empty;
    public string DepartmentSite { get; set; } = string.Empty;
    public string? PositionNo { get; set; }
    public string? PositionNameCn { get; set; }
    public string? PositionNameEn { get; set; }
    public int? PositionSortOrder { get; set; }
    public int Gender { get; set; }
    public DateTime HireDate { get; set; }
    public int IsEmployed { get; set; }
    public int IsPartTime { get; set; }
    public string? LaborNameCn { get; set; }
    public string? LaborNameEn { get; set; }
    public string? NationNameCn { get; set; }
    public string? NationNameEn { get; set; }
}

public class PartTimeAssignmentRowDto
{
    public long UserId { get; set; }
    public long PartTimeDeptId { get; set; }
    public long PartTimePositionId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
}
