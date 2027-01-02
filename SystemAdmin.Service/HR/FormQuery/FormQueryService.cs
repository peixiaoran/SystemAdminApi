using ClosedXML.Excel;
using SystemAdmin.Common.Excel;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.HR.FormQuery.Dto;
using SystemAdmin.Model.HR.FormQuery.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Repository.HR.FormQuery;

namespace SystemAdmin.Service.HR.FormQuery;

public class FormQueryService(
    FormQueryRepository queries,
    LocalizationService localization,
    Language language)
{
    private const string ResourcePrefix = "HR.FormQuery.";

    /// <summary>
    /// 查询请假明细筛选项
    /// </summary>
    public async Task<Result<FormQueryFilterDto>> GetLeaveQueryFilterOptions()
    {
        var departments = await queries.GetDepartments();
        return Result<FormQueryFilterDto>.Ok(new FormQueryFilterDto
        {
            Departments = BuildDepartmentTree(departments),
            FormStatuses = BuildOptions(await queries.GetDictionaries("FormStatus")),
            LeaveTypes = BuildOptions(await queries.GetDictionaries("LeaveType"))
        });
    }

    /// <summary>
    /// 查询销假明细筛选项
    /// </summary>
    public async Task<Result<FormQueryFilterDto>> GetLeaveCancelQueryFilterOptions()
    {
        var departments = await queries.GetDepartments();
        return Result<FormQueryFilterDto>.Ok(new FormQueryFilterDto
        {
            Departments = BuildDepartmentTree(departments),
            FormStatuses = BuildOptions(await queries.GetDictionaries("FormStatus"))
        });
    }

    /// <summary>
    /// 查询出差明细筛选项
    /// </summary>
    public async Task<Result<FormQueryFilterDto>> GetTripQueryFilterOptions()
    {
        var departments = await queries.GetDepartments();
        return Result<FormQueryFilterDto>.Ok(new FormQueryFilterDto
        {
            Departments = BuildDepartmentTree(departments),
            FormStatuses = BuildOptions(await queries.GetDictionaries("FormStatus")),
            Sites = BuildOptions(await queries.GetDictionaries("Sites"))
        });
    }

    /// <summary>
    /// 分页查询请假明细
    /// </summary>
    public async Task<ResultPaged<LeaveQueryDto>> GetLeaveQueryPage(GetLeaveQueryPage filter)
    {
        var departmentIds = await ResolveDepartmentIds(filter.DepartmentId);
        return await queries.GetLeaveQueryPage(filter, departmentIds);
    }

    /// <summary>
    /// 分页查询销假明细
    /// </summary>
    public async Task<ResultPaged<LeaveCancelQueryDto>> GetLeaveCancelQueryPage(GetLeaveCancelQueryPage filter)
    {
        var departmentIds = await ResolveDepartmentIds(filter.DepartmentId);
        return await queries.GetLeaveCancelQueryPage(filter, departmentIds);
    }

    /// <summary>
    /// 分页查询出差明细
    /// </summary>
    public async Task<ResultPaged<TripQueryDto>> GetTripQueryPage(GetTripQueryPage filter)
    {
        var departmentIds = await ResolveDepartmentIds(filter.DepartmentId);
        return await queries.GetTripQueryPage(filter, departmentIds);
    }

    /// <summary>
    /// 导出请假明细 Excel
    /// </summary>
    public async Task<byte[]> ExportLeaveQueryExcel(GetLeaveQueryPage filter)
    {
        var departmentIds = await ResolveDepartmentIds(filter.DepartmentId);
        var rows = await queries.GetLeaveQueryExcelRows(filter, departmentIds);
        using var book = new XLWorkbook();
        var headers = Msg("ExcelLeaveHeaders").Split('|');
        var sheet = CreateSheet(book, Msg("ExcelLeaveSheetName"), headers, [20d, 14d, 14d, 24d, 18d, 18d, 18d, 12d, 30d, 14d, 14d]);
        var line = 1;
        foreach (var row in rows)
        {
            line++;
            sheet.Cell(line, 1).Value = row.FormNo ?? string.Empty;
            sheet.Cell(line, 2).Value = row.ApplicantUserNo ?? string.Empty;
            sheet.Cell(line, 3).Value = row.ApplicantUserName ?? string.Empty;
            sheet.Cell(line, 4).Value = row.DepartmentName ?? string.Empty;
            sheet.Cell(line, 5).Value = row.LeaveTypeName ?? row.LeaveType ?? string.Empty;
            sheet.Cell(line, 6).Value = FormatDateTime(row.StartDateTime, "yyyy-MM-dd HH:mm");
            sheet.Cell(line, 7).Value = FormatDateTime(row.EndDateTime, "yyyy-MM-dd HH:mm");
            WriteDecimalCell(sheet, line, 8, row.LeaveHours);
            sheet.Cell(line, 9).Value = row.LeaveReason ?? string.Empty;
            sheet.Cell(line, 10).Value = row.ApplicantDate.ToString("yyyy-MM-dd");
            sheet.Cell(line, 11).Value = row.FormStatusName ?? string.Empty;
        }
        FinishSheet(sheet, line - 1, headers.Length);
        return SaveWorkbook(book);
    }

    /// <summary>
    /// 导出出差明细 Excel
    /// </summary>
    public async Task<byte[]> ExportLeaveCancelQueryExcel(GetLeaveCancelQueryPage filter)
    {
        var departmentIds = await ResolveDepartmentIds(filter.DepartmentId);
        var rows = await queries.GetLeaveCancelQueryExcelRows(filter, departmentIds);
        using var book = new XLWorkbook();
        var headers = Msg("ExcelLeaveCancelHeaders").Split('|');
        var sheet = CreateSheet(book, Msg("ExcelLeaveCancelSheetName"), headers, [20d, 20d, 14d, 14d, 24d, 18d, 18d, 12d, 14d, 14d]);
        var line = 1;
        foreach (var row in rows)
        {
            line++;
            sheet.Cell(line, 1).Value = row.FormNo ?? string.Empty;
            sheet.Cell(line, 2).Value = row.LeaveRequestNo ?? string.Empty;
            sheet.Cell(line, 3).Value = row.ApplicantUserNo ?? string.Empty;
            sheet.Cell(line, 4).Value = row.ApplicantUserName ?? string.Empty;
            sheet.Cell(line, 5).Value = row.DepartmentName ?? string.Empty;
            sheet.Cell(line, 6).Value = FormatDateTime(row.StartDateTime, "yyyy-MM-dd HH:mm");
            sheet.Cell(line, 7).Value = FormatDateTime(row.EndDateTime, "yyyy-MM-dd HH:mm");
            WriteDecimalCell(sheet, line, 8, row.CancellHours);
            sheet.Cell(line, 9).Value = row.ApplicantDate.ToString("yyyy-MM-dd");
            sheet.Cell(line, 10).Value = row.FormStatusName ?? string.Empty;
        }
        FinishSheet(sheet, line - 1, headers.Length);
        return SaveWorkbook(book);
    }

    /// <summary>
    /// 导出出差明细 Excel
    /// </summary>
    public async Task<byte[]> ExportTripQueryExcel(GetTripQueryPage filter)
    {
        var departmentIds = await ResolveDepartmentIds(filter.DepartmentId);
        var rows = await queries.GetTripQueryExcelRows(filter, departmentIds);
        using var book = new XLWorkbook();
        var headers = Msg("ExcelTripHeaders").Split('|');
        var sheet = CreateSheet(book, Msg("ExcelTripSheetName"), headers, [20d, 14d, 14d, 24d, 18d, 18d, 30d, 14d, 14d, 12d, 14d, 14d]);
        var line = 1;
        foreach (var row in rows)
        {
            line++;
            sheet.Cell(line, 1).Value = row.FormNo ?? string.Empty;
            sheet.Cell(line, 2).Value = row.ApplicantUserNo ?? string.Empty;
            sheet.Cell(line, 3).Value = row.ApplicantUserName ?? string.Empty;
            sheet.Cell(line, 4).Value = row.DepartmentName ?? string.Empty;
            sheet.Cell(line, 5).Value = row.DepartureSiteName ?? row.DepartureSite ?? string.Empty;
            sheet.Cell(line, 6).Value = row.DestinationSiteName ?? row.DestinationSite ?? string.Empty;
            sheet.Cell(line, 7).Value = row.TripReason ?? string.Empty;
            sheet.Cell(line, 8).Value = FormatDateTime(row.StartDate, "yyyy-MM-dd");
            sheet.Cell(line, 9).Value = FormatDateTime(row.EndDate, "yyyy-MM-dd");
            WriteDecimalCell(sheet, line, 10, row.Days);
            sheet.Cell(line, 11).Value = row.ApplicantDate.ToString("yyyy-MM-dd");
            sheet.Cell(line, 12).Value = row.FormStatusName ?? string.Empty;
        }
        FinishSheet(sheet, line - 1, headers.Length);
        return SaveWorkbook(book);
    }

    private async Task<long[]?> ResolveDepartmentIds(string? departmentId)
    {
        if (string.IsNullOrWhiteSpace(departmentId) || !long.TryParse(departmentId, out var rootId))
            return null;
        var departments = await queries.GetDepartments();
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

    private List<DepartmentDropDto> BuildDepartmentTree(List<DepartmentInfoEntity> departments)
    {
        var nodes = departments.Select(dept => new DepartmentDropDto
                             {
                                 DepartmentId = dept.DepartmentId,
                                 DepartmentName = LocalizeName(dept.DepartmentNameCn, dept.DepartmentNameEn),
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

    private List<FormQueryOptionDto> BuildOptions(List<DictionaryInfoEntity> dictionaries)
    {
        return dictionaries.Select(dic => new FormQueryOptionDto
                             {
                                 Code = dic.DicCode,
                                 Name = LocalizeName(dic.DicNameCn, dic.DicNameEn)
                             })
                             .ToList();
    }

    private string LocalizeName(string? nameCn, string? nameEn)
    {
        var name = language.IsChinese ? nameCn : nameEn;
        if (!string.IsNullOrWhiteSpace(name))
            return name;
        name = language.IsChinese ? nameEn : nameCn;
        return name ?? string.Empty;
    }

    private string Msg(string key, params object?[] args)
    {
        return localization.ReturnMsg($"{ResourcePrefix}{key}", args);
    }

    private static string FormatDateTime(DateTime? value, string format)
    {
        return value.HasValue ? value.Value.ToString(format) : string.Empty;
    }

    private static void WriteDecimalCell(IXLWorksheet sheet, int line, int column, decimal? value)
    {
        if (!value.HasValue)
            return;
        sheet.Cell(line, column).Value = value.Value;
        sheet.Cell(line, column).Style.NumberFormat.Format = "0.##";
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
