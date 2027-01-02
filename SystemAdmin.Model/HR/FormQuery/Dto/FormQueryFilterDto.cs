using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;

namespace SystemAdmin.Model.HR.FormQuery.Dto;

public class FormQueryFilterDto
{
    public List<DepartmentDropDto> Departments { get; set; } = [];
    public List<FormQueryOptionDto> FormStatuses { get; set; } = [];
    public List<FormQueryOptionDto> LeaveTypes { get; set; } = [];
    public List<FormQueryOptionDto> Sites { get; set; } = [];
}

public class FormQueryOptionDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}
