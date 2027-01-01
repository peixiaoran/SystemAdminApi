namespace SystemAdmin.Model.HR.BasicInfo.Commands;

public class LeaveBalanceChange
{
    public string UserId { get; set; } = string.Empty;
    public int Year { get; set; }
    public string LeaveType { get; set; } = string.Empty;
    public decimal? RenderHours { get; set; }

    // 编辑、删除时携带列表快照，防止覆盖其他人或签核流程的变动。
    public decimal? OriginalRenderHours { get; set; }
    public decimal? OriginalRemainingHours { get; set; }
}
