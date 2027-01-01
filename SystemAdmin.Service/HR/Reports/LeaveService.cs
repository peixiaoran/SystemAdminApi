using ClosedXML.Excel;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Excel;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.HR.Reports.Dto;
using SystemAdmin.Model.HR.Reports.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Repository.HR.Reports;

namespace SystemAdmin.Service.HR.Reports;

public class LeaveService(
    LocalizationService localization,
    Language language,
    LeaveRepository leaves)
{
    private const string ResourcePrefix = "HR.Reports.Leave.";

    private sealed class ApprovedLeaveRow
    {
        public long ApplicantUserId { get; init; }
        public long DepartmentId { get; init; }
        public string? LeaveType { get; init; }
        public DateTime? StartDateTime { get; init; }
        public DateTime? EndDateTime { get; init; }
        public decimal ActualHours { get; init; }
    }

    /// <summary>
    /// 查询请假统计的筛选项（厂区、部门树与年度）
    /// </summary>
    public async Task<Result<LeaveFilterDto>> GetFilterOptions()
    {
        var departments = await leaves.GetDepartments();
        var leaveYears = await leaves.GetLeaveYears();
        var balanceYears = await leaves.GetBalanceYears();
        var currentYear = DateTime.Today.Year;
        var dataYears = leaveYears.Concat(balanceYears)
                                  .Distinct()
                                  .ToList();
        var years = dataYears.Append(currentYear)
                             .Distinct()
                             .OrderByDescending(year => year)
                             .ToList();
        var defaultYear = leaveYears.Contains(currentYear)
                              ? currentYear
                              : leaveYears.Count > 0
                                    ? leaveYears.Max()
                                    : balanceYears.Contains(currentYear)
                                          ? currentYear
                                          : balanceYears.Count > 0
                                                ? balanceYears.Max()
                                                : currentYear;
        var options = new LeaveFilterDto
        {
            Sites = await BuildSites(departments),
            Departments = BuildDepartmentTree(departments),
            Years = years,
            DefaultYear = defaultYear
        };
        return Result<LeaveFilterDto>.Ok(options);
    }

    /// <summary>
    /// 按筛选条件统计请假与假期余额使用情况
    /// </summary>
    public async Task<Result<LeaveDto>> GetReport(GetLeaveQuery filter)
    {
        var report = await BuildReport(filter);
        return Result<LeaveDto>.Ok(report);
    }

    /// <summary>
    /// 导出请假统计 Excel
    /// </summary>
    public async Task<byte[]> ExportExcel(GetLeaveQuery filter)
    {
        var report = await BuildReport(filter);
        using var book = new XLWorkbook();
        WriteSummarySheet(book, report);
        WriteLeaveTypeSheet(book, report.ByLeaveType);
        WriteDepartmentSheet(book, report.ByDepartment);
        WriteMonthSheet(book, report.ByMonth);
        return SaveWorkbook(book);
    }

    private async Task<LeaveDto> BuildReport(GetLeaveQuery filter)
    {
        var year = filter.Year is >= 1000 and <= 9999 ? filter.Year.Value : DateTime.Today.Year;
        var departments = await leaves.GetDepartments();
        var leaveTypes = await leaves.GetLeaveTypes();
        var leaveTypeLookup = leaveTypes.ToDictionary(dic => dic.DicCode, StringComparer.OrdinalIgnoreCase);
        var leaveTypeOrder = leaveTypes.ToDictionary(dic => dic.DicCode, dic => dic.SortOrder, StringComparer.OrdinalIgnoreCase);
        var departmentIds = ResolveDepartmentIds(departments, filter.DepartmentId);
        var requests = await leaves.GetLeaveRequests(filter.Site, departmentIds, year);
        var cancellations = await leaves.GetApprovedCancellations(year);
        var cancellationsByLeave = BuildCancellationHours(cancellations, year);
        var approvedLeaves = requests.Select(request => BuildApprovedLeave(request, year, cancellationsByLeave))
                                     .Where(leave => leave != null)
                                     .Select(leave => leave!)
                                     .ToList();
        var balances = await leaves.GetBalances(filter.Site, departmentIds, year);
        var totalLeaveHours = approvedLeaves.Sum(leave => leave.ActualHours);
        var totalRender = balances.Sum(row => row.RenderHours);
        var totalUsed = balances.Sum(CalcUsedHours);

        return new LeaveDto
        {
            Summary = new LeaveSummaryDto
            {
                ApprovedFormCount = approvedLeaves.Count,
                TotalLeaveHours = RoundHours(totalLeaveHours),
                LeaveUserCount = approvedLeaves.Select(leave => leave.ApplicantUserId)
                                               .Distinct()
                                               .Count(),
                TotalRenderHours = RoundHours(totalRender),
                TotalUsedHours = RoundHours(totalUsed),
                UsageRate = CalcRate(totalRender, totalUsed)
            },
            ByLeaveType = BuildLeaveTypeStatistics(approvedLeaves, balances, leaveTypeLookup, leaveTypeOrder),
            ByDepartment = BuildDepartmentStatistics(approvedLeaves, balances, departments),
            ByMonth = BuildMonthStatistics(approvedLeaves, year)
        };
    }

    private static Dictionary<long, decimal> BuildCancellationHours(List<LeaveCancellationRowDto> cancellations, int year)
    {
        var hoursByLeave = new Dictionary<long, decimal>();
        foreach (var cancellation in cancellations)
        {
            if (cancellation.LeaveRequestId is not long leaveRequestId
                || cancellation.StartDateTime is not DateTime start
                || cancellation.EndDateTime is not DateTime end)
                continue;
            var hours = LeaveHoursCalculator.CalcHoursInYear(start, end, year);
            if (hours <= 0)
                continue;
            hoursByLeave[leaveRequestId] = hoursByLeave.GetValueOrDefault(leaveRequestId) + hours;
        }
        return hoursByLeave;
    }

    private static ApprovedLeaveRow? BuildApprovedLeave(
        LeaveRequestRowDto request,
        int year,
        Dictionary<long, decimal> cancellationsByLeave)
    {
        if (!string.Equals(request.FormStatus, FormStatus.Approved.ToEnumString(), StringComparison.OrdinalIgnoreCase))
            return null;
        var hasPeriod = request.StartDateTime.HasValue && request.EndDateTime.HasValue;
        var leaveHours = hasPeriod
                             ? LeaveHoursCalculator.CalcHoursInYear(request.StartDateTime!.Value, request.EndDateTime!.Value, year)
                             : request.LeaveHours ?? 0m;
        var cancelledHours = hasPeriod
                                 ? Math.Min(leaveHours, cancellationsByLeave.GetValueOrDefault(request.FormId))
                                 : 0m;
        var actualHours = RoundHours(Math.Max(0m, leaveHours - cancelledHours));
        if (actualHours <= 0)
            return null;
        return new ApprovedLeaveRow
        {
            ApplicantUserId = request.ApplicantUserId,
            DepartmentId = request.DepartmentId,
            LeaveType = request.LeaveType,
            StartDateTime = request.StartDateTime,
            EndDateTime = request.EndDateTime,
            ActualHours = actualHours
        };
    }

    private async Task<List<StructureDistributionItemDto>> BuildSites(List<DepartmentInfoEntity> departments)
    {
        var dictionary = await leaves.GetSiteDictionary();
        var usedSites = departments.Select(dept => (dept.Site ?? string.Empty).Trim())
                                   .Where(site => site.Length > 0)
                                   .Distinct(StringComparer.OrdinalIgnoreCase)
                                   .ToList();
        var sites = new List<StructureDistributionItemDto>();
        foreach (var dic in dictionary)
        {
            var match = usedSites.FirstOrDefault(site => string.Equals(site, dic.DicCode, StringComparison.OrdinalIgnoreCase));
            if (match == null)
                continue;
            usedSites.Remove(match);
            sites.Add(BuildDistributionItem(dic.DicCode, LocalizeName(dic.DicNameCn, dic.DicNameEn, "SiteUnset")));
        }
        foreach (var code in usedSites.OrderBy(site => site, StringComparer.OrdinalIgnoreCase))
            sites.Add(BuildDistributionItem(code, code));
        return sites;
    }

    private List<DepartmentDropDto> BuildDepartmentTree(List<DepartmentInfoEntity> departments)
    {
        var nodes = departments.Select(dept => new DepartmentDropDto
                             {
                                 DepartmentId = dept.DepartmentId,
                                 DepartmentName = LocalizeName(dept.DepartmentNameCn, dept.DepartmentNameEn, "DepartmentUnset"),
                                 ParentId = dept.ParentId
                             })
                             .ToList();
        var lookup = nodes.ToDictionary(node => node.DepartmentId);
        var roots = new List<DepartmentDropDto>();
        foreach (var node in nodes)
        {
            if (node.ParentId is long parentId && lookup.TryGetValue(parentId, out var parent))
                parent.DepartmentChildList.Add(node);
            else
                roots.Add(node);
        }
        return roots;
    }

    private static long[]? ResolveDepartmentIds(List<DepartmentInfoEntity> departments, string? departmentId)
    {
        if (string.IsNullOrWhiteSpace(departmentId) || !long.TryParse(departmentId, out var rootId))
            return null;
        if (departments.All(dept => dept.DepartmentId != rootId))
            return [];
        var children = departments.GroupBy(dept => dept.ParentId ?? 0)
                                  .ToDictionary(group => group.Key, group => group.Select(dept => dept.DepartmentId).ToList());
        var result = new List<long>();
        var queue = new Queue<long>();
        queue.Enqueue(rootId);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            result.Add(current);
            if (!children.TryGetValue(current, out var next))
                continue;
            foreach (var child in next)
                queue.Enqueue(child);
        }
        return result.ToArray();
    }

    private List<LeaveTypeStatisticDto> BuildLeaveTypeStatistics(
        List<ApprovedLeaveRow> approvedLeaves,
        List<LeaveBalanceRowDto> balances,
        Dictionary<string, DictionaryInfoEntity> leaveTypeLookup,
        Dictionary<string, int> leaveTypeOrder)
    {
        var leaveGroups = approvedLeaves.GroupBy(leave => NormalizeLeaveType(leave.LeaveType), StringComparer.OrdinalIgnoreCase)
                                        .ToDictionary(group => group.Key, group => new
                                        {
                                            FormCount = group.Count(),
                                            Hours = group.Sum(leave => leave.ActualHours)
                                        }, StringComparer.OrdinalIgnoreCase);
        var balanceGroups = balances.GroupBy(balance => NormalizeLeaveType(balance.LeaveType), StringComparer.OrdinalIgnoreCase)
                                    .ToDictionary(group => group.Key, group => new
                                    {
                                        RenderHours = group.Sum(row => row.RenderHours),
                                        UsedHours = group.Sum(CalcUsedHours)
                                    }, StringComparer.OrdinalIgnoreCase);
        var codes = leaveGroups.Keys.Concat(balanceGroups.Keys)
                          .Distinct(StringComparer.OrdinalIgnoreCase)
                          .ToList();
        return codes.Select(code =>
                        {
                            var leave = leaveGroups.GetValueOrDefault(code);
                            var balance = balanceGroups.GetValueOrDefault(code);
                            var render = balance?.RenderHours ?? 0m;
                            var used = balance?.UsedHours ?? 0m;
                            return new LeaveTypeStatisticDto
                            {
                                Code = code,
                                Name = ResolveLeaveTypeName(code, leaveTypeLookup),
                                FormCount = leave?.FormCount ?? 0,
                                LeaveHours = RoundHours(leave?.Hours ?? 0m),
                                RenderHours = RoundHours(render),
                                UsedHours = RoundHours(used),
                                UsageRate = CalcRate(render, used)
                            };
                        })
                        .OrderBy(item => GetOrder(leaveTypeOrder, item.Code))
                        .ThenBy(item => item.Name)
                        .ToList();
    }

    private List<LeaveDepartmentStatisticDto> BuildDepartmentStatistics(
        List<ApprovedLeaveRow> approvedLeaves,
        List<LeaveBalanceRowDto> balances,
        List<DepartmentInfoEntity> departments)
    {
        var departmentLookup = departments.ToDictionary(dept => dept.DepartmentId);
        var leaveGroups = approvedLeaves.GroupBy(leave => leave.DepartmentId)
                                        .ToDictionary(group => group.Key, group => new
                                        {
                                            FormCount = group.Count(),
                                            Hours = group.Sum(leave => leave.ActualHours)
                                        });
        var balanceGroups = balances.GroupBy(balance => balance.DepartmentId)
                                    .ToDictionary(group => group.Key, group => new
                                    {
                                        RenderHours = group.Sum(row => row.RenderHours),
                                        UsedHours = group.Sum(CalcUsedHours)
                                    });
        var departmentIds = leaveGroups.Keys.Concat(balanceGroups.Keys)
                                    .Distinct()
                                    .ToList();
        return departmentIds.Select(departmentId =>
                               {
                                   var leave = leaveGroups.GetValueOrDefault(departmentId);
                                   var balance = balanceGroups.GetValueOrDefault(departmentId);
                                   var render = balance?.RenderHours ?? 0m;
                                   var used = balance?.UsedHours ?? 0m;
                                   return new LeaveDepartmentStatisticDto
                                   {
                                       Code = departmentId.ToString(),
                                       Name = ResolveDepartmentName(departmentId, departmentLookup, balances),
                                       FormCount = leave?.FormCount ?? 0,
                                       LeaveHours = RoundHours(leave?.Hours ?? 0m),
                                       RenderHours = RoundHours(render),
                                       UsedHours = RoundHours(used),
                                       UsageRate = CalcRate(render, used)
                                   };
                               })
                               .OrderByDescending(item => item.LeaveHours)
                               .ThenByDescending(item => item.UsedHours)
                               .ThenBy(item => item.Name)
                               .ToList();
    }

    private List<LeaveMonthlyStatisticDto> BuildMonthStatistics(List<ApprovedLeaveRow> approvedLeaves, int year)
    {
        var grouped = approvedLeaves.GroupBy(leave => ResolveMonth(leave, year))
                                    .ToDictionary(group => group.Key, group => new
                                    {
                                        FormCount = group.Count(),
                                        Hours = group.Sum(leave => leave.ActualHours)
                                    });
        return Enumerable.Range(1, 12)
                         .Select(month =>
                         {
                             var stat = grouped.GetValueOrDefault(month);
                             return new LeaveMonthlyStatisticDto
                             {
                                 Code = month.ToString(),
                                 Name = Msg("MonthName", month),
                                 FormCount = stat?.FormCount ?? 0,
                                 LeaveHours = RoundHours(stat?.Hours ?? 0m)
                             };
                         })
                         .ToList();
    }

    private static int ResolveMonth(ApprovedLeaveRow leave, int year)
    {
        if (leave.StartDateTime is not DateTime start)
            return 1;
        if (start.Year == year)
            return start.Month;
        if (leave.EndDateTime is DateTime end && end.Year == year)
            return end.Month;
        return start.Month;
    }

    private string ResolveDepartmentName(
        long departmentId,
        Dictionary<long, DepartmentInfoEntity> lookup,
        List<LeaveBalanceRowDto> balances)
    {
        var department = lookup.GetValueOrDefault(departmentId);
        if (department != null)
            return LocalizeName(department.DepartmentNameCn, department.DepartmentNameEn, "DepartmentUnset");
        var balance = balances.FirstOrDefault(row => row.DepartmentId == departmentId);
        return LocalizeName(balance?.DepartmentNameCn, balance?.DepartmentNameEn, "DepartmentUnset");
    }

    private string ResolveLeaveTypeName(string? code, Dictionary<string, DictionaryInfoEntity> lookup)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Msg("LeaveTypeUnset");
        if (!lookup.TryGetValue(code, out var dic))
            return code;
        return LocalizeName(dic.DicNameCn, dic.DicNameEn, "LeaveTypeUnset");
    }

    private static string NormalizeLeaveType(string? leaveType)
    {
        return leaveType?.Trim() ?? string.Empty;
    }

    private static StructureDistributionItemDto BuildDistributionItem(string code, string name)
    {
        return new StructureDistributionItemDto
        {
            Code = code,
            Name = name
        };
    }

    private static int GetOrder(Dictionary<string, int> order, string code)
    {
        return order.TryGetValue(code, out var index) ? index : int.MaxValue;
    }

    private static decimal CalcUsedHours(LeaveBalanceRowDto row)
    {
        return Math.Max(0m, row.RenderHours - row.RemainingHours);
    }

    private static decimal CalcRate(decimal renderHours, decimal usedHours)
    {
        return renderHours <= 0m ? 0m : decimal.Round(usedHours / renderHours, 4);
    }

    private static decimal RoundHours(decimal value)
    {
        return decimal.Round(value, 2, MidpointRounding.AwayFromZero);
    }

    private string LocalizeName(string? nameCn, string? nameEn, string fallbackKey)
    {
        var name = language.IsChinese ? nameCn : nameEn;
        if (!string.IsNullOrWhiteSpace(name))
            return name;
        name = language.IsChinese ? nameEn : nameCn;
        return string.IsNullOrWhiteSpace(name) ? Msg(fallbackKey) : name;
    }

    private string Msg(string key, params object?[] args)
    {
        return localization.ReturnMsg($"{ResourcePrefix}{key}", args);
    }

    private void WriteSummarySheet(XLWorkbook book, LeaveDto report)
    {
        var headers = Msg("ExcelSummaryHeaders").Split('|');
        var sheet = CreateSheet(book, Msg("ExcelSummaryTitle"), headers, [24d, 14d]);
        var rows = new (string Label, object Value, string Format)[]
        {
            (Msg("SummaryApprovedForms"), report.Summary.ApprovedFormCount, string.Empty),
            (Msg("SummaryTotalLeaveHours"), report.Summary.TotalLeaveHours, "0.##"),
            (Msg("SummaryLeaveUsers"), report.Summary.LeaveUserCount, string.Empty),
            (Msg("SummaryTotalRender"), report.Summary.TotalRenderHours, "0.##"),
            (Msg("SummaryTotalUsed"), report.Summary.TotalUsedHours, "0.##"),
            (Msg("SummaryUsageRate"), report.Summary.UsageRate, "0.00%")
        };
        var line = 1;
        foreach (var row in rows)
        {
            line++;
            sheet.Cell(line, 1).Value = row.Label;
            if (row.Value is int count)
            {
                sheet.Cell(line, 2).Value = count;
            }
            else
            {
                sheet.Cell(line, 2).Value = (decimal)row.Value;
                if (row.Format.Length > 0)
                    sheet.Cell(line, 2).Style.NumberFormat.Format = row.Format;
            }
        }
        FinishSheet(sheet, line - 1, headers.Length);
        sheet.Range(2, 1, line, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
    }

    private void WriteLeaveTypeSheet(XLWorkbook book, List<LeaveTypeStatisticDto> items)
    {
        var headers = Msg("ExcelLeaveTypeHeaders").Split('|');
        var sheet = CreateSheet(book, Msg("DimensionLeaveType"), headers, [30d, 12d, 12d, 12d, 12d, 12d]);
        var line = 1;
        foreach (var item in items)
        {
            line++;
            sheet.Cell(line, 1).Value = item.Name;
            sheet.Cell(line, 2).Value = item.FormCount;
            sheet.Cell(line, 3).Value = item.LeaveHours;
            sheet.Cell(line, 4).Value = item.RenderHours;
            sheet.Cell(line, 5).Value = item.UsedHours;
            sheet.Cell(line, 6).Value = item.UsageRate;
            sheet.Cell(line, 3).Style.NumberFormat.Format = "0.##";
            sheet.Cell(line, 4).Style.NumberFormat.Format = "0.##";
            sheet.Cell(line, 5).Style.NumberFormat.Format = "0.##";
            sheet.Cell(line, 6).Style.NumberFormat.Format = "0.00%";
        }
        FinishSheet(sheet, line - 1, headers.Length);
    }

    private void WriteDepartmentSheet(XLWorkbook book, List<LeaveDepartmentStatisticDto> items)
    {
        var headers = Msg("ExcelDepartmentHeaders").Split('|');
        var sheet = CreateSheet(book, Msg("DimensionDepartment"), headers, [30d, 12d, 12d, 12d, 12d, 12d]);
        var line = 1;
        foreach (var item in items)
        {
            line++;
            sheet.Cell(line, 1).Value = item.Name;
            sheet.Cell(line, 2).Value = item.FormCount;
            sheet.Cell(line, 3).Value = item.LeaveHours;
            sheet.Cell(line, 4).Value = item.RenderHours;
            sheet.Cell(line, 5).Value = item.UsedHours;
            sheet.Cell(line, 6).Value = item.UsageRate;
            sheet.Cell(line, 3).Style.NumberFormat.Format = "0.##";
            sheet.Cell(line, 4).Style.NumberFormat.Format = "0.##";
            sheet.Cell(line, 5).Style.NumberFormat.Format = "0.##";
            sheet.Cell(line, 6).Style.NumberFormat.Format = "0.00%";
        }
        FinishSheet(sheet, line - 1, headers.Length);
    }

    private void WriteMonthSheet(XLWorkbook book, List<LeaveMonthlyStatisticDto> items)
    {
        var headers = Msg("ExcelMonthHeaders").Split('|');
        var sheet = CreateSheet(book, Msg("DimensionMonth"), headers, [16d, 12d, 12d]);
        var line = 1;
        foreach (var item in items)
        {
            line++;
            sheet.Cell(line, 1).Value = item.Name;
            sheet.Cell(line, 2).Value = item.FormCount;
            sheet.Cell(line, 3).Value = item.LeaveHours;
            sheet.Cell(line, 3).Style.NumberFormat.Format = "0.##";
        }
        FinishSheet(sheet, line - 1, headers.Length);
    }

    private static IXLWorksheet CreateSheet(XLWorkbook book, string name, string[] headers, double[] widths)
    {
        var sheet = book.AddWorksheet(name);
        for (var index = 0; index < headers.Length; index++)
        {
            sheet.Cell(1, index + 1).Value = headers[index];
            sheet.Column(index + 1).Width = widths[index];
        }
        sheet.Row(1).Height = ExcelStyleHelper.StandardHeaderHeight;
        return sheet;
    }

    private static void FinishSheet(IXLWorksheet sheet, int dataRowCount, int columnCount)
    {
        var range = sheet.Range(1, 1, dataRowCount + 1, columnCount);
        range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        if (dataRowCount > 0)
            sheet.Range(2, 1, dataRowCount + 1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        var headerStyle = sheet.Range(1, 1, 1, columnCount).Style;
        headerStyle.Font.Bold = true;
        headerStyle.Fill.BackgroundColor = XLColor.FromHtml(ExcelStyleHelper.StandardHeaderColor);
        headerStyle.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
    }

    private static byte[] SaveWorkbook(XLWorkbook book)
    {
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }
}
