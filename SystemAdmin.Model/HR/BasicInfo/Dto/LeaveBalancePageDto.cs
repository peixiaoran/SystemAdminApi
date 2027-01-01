using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.HR.BasicInfo.Dto;

public class LeaveEmployeeDto
{
    [JsonConverter(typeof(LongToStringConverter))]
    public long UserId { get; set; }
    public string UserNo { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
}

public class LeaveBalancePageDto : LeaveEmployeeDto
{
    public int Year { get; set; }
    public List<LeaveBalanceDetailDto> Balances { get; set; } = [];
}

public class LeaveBalanceExportDto : LeaveEmployeeDto
{
    public int Year { get; set; }
    public string LeaveType { get; set; } = string.Empty;
    public decimal RenderHours { get; set; }
    public decimal RemainingHours { get; set; }
}

public class LeaveBalanceDetailDto
{
    public string LeaveType { get; set; } = string.Empty;
    public decimal RenderHours { get; set; }
    public decimal RemainingHours { get; set; }
    public int RecordCount { get; set; }
}
