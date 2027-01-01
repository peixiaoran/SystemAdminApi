using ClosedXML.Excel;
using Microsoft.AspNetCore.Http;
using SqlSugar;
using System.Globalization;
using System.IO.Compression;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Excel;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Dto;
using SystemAdmin.Model.HR.BasicInfo.Commands;
using SystemAdmin.Model.HR.BasicInfo.Dto;
using SystemAdmin.Model.HR.BasicInfo.Entity;
using SystemAdmin.Model.HR.BasicInfo.Queries;
using SystemAdmin.Repository.FormBusiness.Forms;
using SystemAdmin.Repository.HR.BasicInfo;

namespace SystemAdmin.Service.HR.BasicInfo;

public class LeaveBalanceService(
    SqlSugarScope db,
    CurrentUser currentUser,
    LocalizationService localization,
    LeaveBalanceRepository balances,
    LeaveRequestRepository requests)
{
    private const string ResourcePrefix = "HR.BasicInfo.";

    private const int HoursPerDay = 8;
    private const int MaxImportHours = 9999;
    private const int MaxRows = 10000;
    private const int ImportColumns = 6;
    private const int ExportColumns = 9;
    private const int ImportBatchSize = 500;
    private const long MaxFileBytes = 5 * 1024 * 1024;
    private const long MaxWorkbookBytes = 50 * 1024 * 1024;

    private sealed record ImportRow(int Line, int Year, string UserNo, string LeaveType, int Hours);

    /// <summary>
    /// 新增年度假别额度，初始剩余时数等于给予时数。
    /// </summary>
    public async Task<Result<int>> Insert(LeaveBalanceChange input)
    {
        if (!TryGetBalanceKey(input, out var userId))
            return Result<int>.Failure(
                localization.ReturnMsg($"{ResourcePrefix}InvalidKey"),
                ResultStatus.SystemError);

        if (input.RenderHours is not decimal hours || !IsValidHours(hours))
            return Result<int>.Failure(
                localization.ReturnMsg($"{ResourcePrefix}InvalidHours"),
                ResultStatus.SystemError);

        return await db.ExecuteInTranAsync(async () =>
        {
            var matches = await balances.GetForUpdate(userId, input.Year, input.LeaveType);
            if (matches.Count > 0)
                return Result<int>.Failure(
                    localization.ReturnMsg($"{ResourcePrefix}Duplicate"),
                    ResultStatus.SystemError);

            if (!await balances.IsEmployed(userId))
                return Result<int>.Failure(
                    localization.ReturnMsg($"{ResourcePrefix}InvalidKey"),
                    ResultStatus.SystemError);

            var entity = new LeaveBalanceEntity
            {
                UserId = userId,
                Year = input.Year,
                LeaveType = input.LeaveType,
                RenderHours = hours,
                RemainingHours = hours,
                CreatedBy = currentUser.UserId,
                CreatedDate = DateTime.Now
            };

            var count = await balances.Insert(entity);
            return Result<int>.Ok(count);
        });
    }

    /// <summary>
    /// 调整年度假别额度，保留已用时数和请假单占用的时数。
    /// </summary>
    public async Task<Result<int>> Update(List<LeaveBalanceChange> inputs)
    {
        if (inputs.Count is < 1 or > 3 || inputs.Any(input => input == null))
            return Result<int>.Failure(
                localization.ReturnMsg($"{ResourcePrefix}InvalidKey"),
                ResultStatus.SystemError);

        var first = inputs[0];
        if (!TryGetBalanceKey(first, out var userId))
            return Result<int>.Failure(
                localization.ReturnMsg($"{ResourcePrefix}InvalidKey"),
                ResultStatus.SystemError);

        var types = new HashSet<string>();
        foreach (var input in inputs)
        {
            if (input.UserId != first.UserId || input.Year != first.Year
                || !SupportsBalance(input.LeaveType) || !types.Add(input.LeaveType))
                return Result<int>.Failure(
                    localization.ReturnMsg($"{ResourcePrefix}InvalidKey"),
                    ResultStatus.SystemError);

            if (input.RenderHours is not decimal hours || !IsValidHours(hours))
                return Result<int>.Failure(
                    localization.ReturnMsg($"{ResourcePrefix}InvalidHours"),
                    ResultStatus.SystemError);
        }

        return await db.ExecuteInTranAsync(async () =>
        {
            // 按固定顺序锁定记录，全部校验通过后再写入。
            var changes = new List<LeaveBalanceEntity>();
            foreach (var input in inputs.OrderBy(item => item.LeaveType))
            {
                var matches = await balances.GetForUpdate(userId, input.Year, input.LeaveType);
                if (matches.Count > 1)
                    return Result<int>.Failure(
                        localization.ReturnMsg($"{ResourcePrefix}Duplicate"),
                        ResultStatus.SystemError);

                var current = matches.SingleOrDefault();
                if (current == null
                    || current.RenderHours != input.OriginalRenderHours
                    || current.RemainingHours != input.OriginalRemainingHours)
                    return Result<int>.Failure(
                        localization.ReturnMsg($"{ResourcePrefix}Changed"),
                        ResultStatus.SystemError);

                var hours = input.RenderHours!.Value;
                var usedHours = current.RenderHours - current.RemainingHours;
                if (usedHours < 0 || hours < usedHours)
                    return Result<int>.Failure(
                        localization.ReturnMsg($"{ResourcePrefix}Used"),
                        ResultStatus.SystemError);

                var remainingHours = hours - usedHours;
                if (hours < current.RenderHours)
                {
                    var pendingHours = await GetPendingHours(userId, input.Year, input.LeaveType);
                    if (pendingHours > remainingHours)
                        return Result<int>.Failure(
                            localization.ReturnMsg($"{ResourcePrefix}Reserved"),
                            ResultStatus.SystemError);
                }

                current.RenderHours = hours;
                current.RemainingHours = remainingHours;
                current.ModifiedBy = currentUser.UserId;
                current.ModifiedDate = DateTime.Now;
                changes.Add(current);
            }

            foreach (var change in changes)
            {
                if (await balances.Update(change) != 1)
                    throw new BusinessException(
                        localization.ReturnMsg($"{ResourcePrefix}Changed"),
                        ResultStatus.SystemError);
            }

            return Result<int>.Ok(changes.Count);
        });
    }

    /// <summary>
    /// 删除未使用且未被请假单占用的年度假别额度。
    /// </summary>
    public async Task<Result<int>> Delete(LeaveBalanceChange input)
    {
        if (!TryGetBalanceKey(input, out var userId))
            return Result<int>.Failure(
                localization.ReturnMsg($"{ResourcePrefix}InvalidKey"),
                ResultStatus.SystemError);

        return await db.ExecuteInTranAsync(async () =>
        {
            var matches = await balances.GetForUpdate(userId, input.Year, input.LeaveType);
            if (matches.Count > 1)
                return Result<int>.Failure(
                    localization.ReturnMsg($"{ResourcePrefix}Duplicate"),
                    ResultStatus.SystemError);

            var current = matches.SingleOrDefault();
            if (current == null
                || current.RenderHours != input.OriginalRenderHours
                || current.RemainingHours != input.OriginalRemainingHours)
                return Result<int>.Failure(
                    localization.ReturnMsg($"{ResourcePrefix}Changed"),
                    ResultStatus.SystemError);

            if (current.RenderHours != current.RemainingHours)
                return Result<int>.Failure(
                    localization.ReturnMsg($"{ResourcePrefix}Used"),
                    ResultStatus.SystemError);

            var pendingHours = await GetPendingHours(userId, input.Year, input.LeaveType);
            if (pendingHours > 0)
                return Result<int>.Failure(
                    localization.ReturnMsg($"{ResourcePrefix}Reserved"),
                    ResultStatus.SystemError);

            var count = await balances.Delete(current);
            return Result<int>.Ok(count);
        });
    }

    /// <summary>
    /// 分页查询人员年度假别。
    /// </summary>
    public async Task<ResultPaged<LeaveBalancePageDto>> GetPage(GetLeaveBalancePage filter)
    {
        return await balances.GetPage(filter);
    }

    /// <summary>
    /// 按工号或姓名搜索在职人员。
    /// </summary>
    public async Task<Result<List<LeaveEmployeeDto>>> SearchEmployees(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return Result<List<LeaveEmployeeDto>>.Ok([]);

        var employees = await balances.SearchEmployees(keyword.Trim());
        return Result<List<LeaveEmployeeDto>>.Ok(employees);
    }

    /// <summary>
    /// 查询 LeaveType 字典中的全部假别。
    /// </summary>
    public async Task<Result<List<LeaveTypeDropDto>>> GetLeaveTypeDrop()
    {
        var types = await requests.GetLeaveTypeDrop();
        return Result<List<LeaveTypeDropDto>>.Ok(types);
    }

    /// <summary>
    /// 生成当前语言的年度假别导入模板。
    /// </summary>
    public async Task<byte[]> CreateExcelTemplate()
    {
        var types = await GetImportTypes();
        using var book = new XLWorkbook();
        var sheet = CreateSheet(book, ImportColumns, "ExcelImportHeaders");
        sheet.Range(2, 2, MaxRows + 1, 2).Style.NumberFormat.Format = "@";
        sheet.Range(2, 1, MaxRows + 1, 1)
             .CreateDataValidation()
             .WholeNumber.Between(1000, 9999);
        sheet.Range(2, 5, MaxRows + 1, 5)
             .CreateDataValidation()
             .List($"\"{string.Join(",", types.Keys)}\"");
        sheet.Range(2, 6, MaxRows + 1, 6)
             .CreateDataValidation()
             .WholeNumber.Between(0, MaxImportHours);
        return SaveWorkbook(book);
    }

    /// <summary>
    /// 校验 Excel 后更新已有额度并新增缺少的额度。
    /// </summary>
    public async Task<Result<int>> ImportExcel(IFormFile? file)
    {
        if (file == null
            || file.Length is 0 or > MaxFileBytes
            || !string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
            return Result<int>.Failure(
                localization.ReturnMsg($"{ResourcePrefix}ExcelFile"),
                ResultStatus.SystemError);

        var types = await GetImportTypes();
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        var rows = ReadRows(stream, types);
        if (rows.Count == 0)
            return Result<int>.Failure(
                localization.ReturnMsg($"{ResourcePrefix}ExcelEmpty"),
                ResultStatus.SystemError);

        return await db.ExecuteInTranAsync(async () =>
        {
            var employees = new List<LeaveEmployeeDto>();
            var numbers = rows.Select(row => row.UserNo)
                              .Distinct(StringComparer.OrdinalIgnoreCase);
            foreach (var chunk in numbers.Chunk(ImportBatchSize))
                employees.AddRange(await balances.GetEmployedByNumbers(chunk));

            var lookup = employees.ToLookup(user => user.UserNo, StringComparer.OrdinalIgnoreCase);
            var entities = new List<LeaveBalanceEntity>();
            var linesByBalance = new Dictionary<(long UserId, int Year, string LeaveType), int>();
            var now = DateTime.Now;
            foreach (var row in rows)
            {
                var matches = lookup[row.UserNo];
                if (matches.Count() != 1)
                    throw new BusinessException(
                        localization.ReturnMsg(
                            $"{ResourcePrefix}ExcelRow",
                            row.Line,
                            localization.ReturnMsg($"{ResourcePrefix}ExcelNumber")),
                        ResultStatus.SystemError);

                var id = matches.Single().UserId;
                if (!linesByBalance.TryAdd((id, row.Year, row.LeaveType), row.Line))
                    throw new BusinessException(
                        localization.ReturnMsg(
                            $"{ResourcePrefix}ExcelRow",
                            row.Line,
                            localization.ReturnMsg($"{ResourcePrefix}ExcelDuplicate")),
                        ResultStatus.SystemError);

                entities.Add(new LeaveBalanceEntity
                {
                    UserId = id,
                    Year = row.Year,
                    LeaveType = row.LeaveType,
                    RenderHours = row.Hours,
                    RemainingHours = row.Hours,
                    CreatedBy = currentUser.UserId,
                    CreatedDate = now
                });
            }

            var additions = new List<LeaveBalanceEntity>();
            var updates = new List<LeaveBalanceEntity>();

            // 在事务内锁定目标记录，整批校验通过后再写入。
            foreach (var batch in entities.OrderBy(item => item.UserId).Chunk(ImportBatchSize))
            {
                var ids = batch.Select(item => item.UserId)
                               .Distinct()
                               .ToArray();
                var years = batch.Select(item => item.Year)
                                 .Distinct()
                                 .ToArray();
                var existing = (await balances.GetExistingForImport(ids, years))
                               .ToLookup(item => (item.UserId, item.Year, item.LeaveType));
                foreach (var item in batch)
                {
                    var key = (item.UserId, item.Year, item.LeaveType);
                    var line = linesByBalance[key];
                    var matches = existing[key];
                    if (matches.Count() > 1)
                        throw new BusinessException(
                            localization.ReturnMsg(
                                $"{ResourcePrefix}ExcelRow",
                                line,
                                localization.ReturnMsg($"{ResourcePrefix}Duplicate")),
                            ResultStatus.SystemError);

                    var current = matches.SingleOrDefault();
                    if (current == null)
                    {
                        additions.Add(item);
                        continue;
                    }

                    var usedHours = current.RenderHours - current.RemainingHours;
                    if (usedHours < 0 || item.RenderHours < usedHours)
                        throw new BusinessException(
                            localization.ReturnMsg(
                                $"{ResourcePrefix}ExcelRow",
                                line,
                                localization.ReturnMsg($"{ResourcePrefix}Used")),
                            ResultStatus.SystemError);

                    var remainingHours = item.RenderHours - usedHours;
                    if (item.RenderHours < current.RenderHours)
                    {
                        var pendingHours = await GetPendingHours(item.UserId, item.Year, item.LeaveType);
                        if (pendingHours > remainingHours)
                            throw new BusinessException(
                                localization.ReturnMsg(
                                    $"{ResourcePrefix}ExcelRow",
                                    line,
                                    localization.ReturnMsg($"{ResourcePrefix}Reserved")),
                                ResultStatus.SystemError);
                    }

                    current.RenderHours = item.RenderHours;
                    current.RemainingHours = remainingHours;
                    current.ModifiedBy = currentUser.UserId;
                    current.ModifiedDate = now;
                    updates.Add(current);
                }
            }

            foreach (var update in updates)
            {
                if (await balances.Update(update) != 1)
                {
                    var line = linesByBalance[(update.UserId, update.Year, update.LeaveType)];
                    throw new BusinessException(
                        localization.ReturnMsg(
                            $"{ResourcePrefix}ExcelRow",
                            line,
                            localization.ReturnMsg($"{ResourcePrefix}Changed")),
                        ResultStatus.SystemError);
                }
            }

            if (additions.Count > 0)
                await balances.InsertBatch(additions);

            return Result<int>.Ok(entities.Count);
        });
    }

    /// <summary>
    /// 导出符合筛选条件的年度假别明细。
    /// </summary>
    public async Task<byte[]> ExportExcel(GetLeaveBalancePage filter)
    {
        var rows = await balances.GetExportRows(filter);
        var types = await requests.GetLeaveTypeDrop();
        var names = types.ToDictionary(type => type.LeaveType, type => type.LeaveTypeName);
        using var book = new XLWorkbook();
        var sheet = CreateSheet(book, ExportColumns, "ExcelHeaders");
        var line = 1;
        foreach (var row in rows)
        {
            line++;
            sheet.Cell(line, 1).Value = row.Year;
            sheet.Cell(line, 2).Value = row.UserNo;
            sheet.Cell(line, 3).Value = row.UserName;
            sheet.Cell(line, 4).Value = row.DepartmentName;
            sheet.Cell(line, 5).Value = names.GetValueOrDefault(row.LeaveType, row.LeaveType);
            sheet.Cell(line, 6).Value = row.RenderHours / HoursPerDay;
            sheet.Cell(line, 7).Value = row.RenderHours;
            sheet.Cell(line, 8).Value = row.RenderHours - row.RemainingHours;
            sheet.Cell(line, 9).Value = row.RemainingHours;
        }
        var exportRange = sheet.Range(1, 1, line, ExportColumns);
        exportRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        exportRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        exportRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        sheet.Range(1, 4, line, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;

        sheet.Column(2).Width = 14;
        sheet.Column(3).Width = 24;
        sheet.Column(6).Width = 16;
        sheet.Column(7).Width = 17;
        sheet.Column(8).Width = 15;
        sheet.Column(9).Width = 18;

        return SaveWorkbook(book);
    }

    private static bool TryGetBalanceKey(LeaveBalanceChange input, out long userId)
    {
        return long.TryParse(input.UserId, out userId)
               && userId > 0
               && input.Year is >= 1000 and <= 9999
               && SupportsBalance(input.LeaveType);
    }

    private static bool SupportsBalance(string type)
    {
        return type is nameof(LeaveType.Annual) or nameof(LeaveType.Sick) or nameof(LeaveType.Personal);
    }

    private static bool IsValidHours(decimal hours)
    {
        return hours is >= 0 and <= 9999.99m && decimal.Round(hours, 2) == hours;
    }

    // 与请假送审使用相同的跨年拆分及占用计算规则。
    private async Task<decimal> GetPendingHours(long userId, int year, string leaveType)
    {
        var leaves = await requests.GetApplicantPendingLeaves(userId, 0);
        var pendingHours = LeaveValidator.CalcPendingHours(leaves);
        return pendingHours.GetValueOrDefault((year, leaveType));
    }

    private async Task<Dictionary<string, string>> GetImportTypes()
    {
        var dictionary = await requests.GetLeaveTypeDrop();
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var code in new[] { nameof(LeaveType.Annual), nameof(LeaveType.Personal) })
        {
            var matches = dictionary.Where(type => type.LeaveType == code)
                                    .ToList();
            if (matches.Count != 1
                || string.IsNullOrWhiteSpace(matches[0].LeaveTypeName)
                || !names.TryAdd(matches[0].LeaveTypeName.Trim(), code))
                throw new BusinessException(
                    localization.ReturnMsg($"{ResourcePrefix}ExcelDictionary"),
                    ResultStatus.SystemError);
        }
        return names;
    }

    private List<ImportRow> ReadRows(Stream stream, Dictionary<string, string> types)
    {
        using var book = OpenWorkbook(stream);
        var sheet = book.Worksheets.FirstOrDefault();
        var headers = localization.ReturnMsg($"{ResourcePrefix}ExcelImportHeaders").Split('|');
        if (sheet == null || sheet.Row(1).LastCellUsed()?.Address.ColumnNumber != ImportColumns)
            throw new BusinessException(
                localization.ReturnMsg($"{ResourcePrefix}ExcelHeader"),
                ResultStatus.SystemError);
        for (var col = 1; col <= ImportColumns; col++)
        {
            if (sheet.Cell(1, col).HasFormula || sheet.Cell(1, col).GetString().Trim() != headers[col - 1])
                throw new BusinessException(
                    localization.ReturnMsg($"{ResourcePrefix}ExcelHeader"),
                    ResultStatus.SystemError);
        }

        var rows = new List<ImportRow>();
        foreach (var row in sheet.RowsUsed().Skip(1))
        {
            var line = row.RowNumber();
            if (line > MaxRows + 1)
                throw new BusinessException(
                    localization.ReturnMsg($"{ResourcePrefix}ExcelFile"),
                    ResultStatus.SystemError);
            if (row.Cell(1).HasFormula
                || row.Cell(2).HasFormula
                || row.Cell(5).HasFormula
                || row.Cell(6).HasFormula)
                throw new BusinessException(
                    localization.ReturnMsg(
                        $"{ResourcePrefix}ExcelRow",
                        line,
                        localization.ReturnMsg($"{ResourcePrefix}ExcelFormula")),
                    ResultStatus.SystemError);

            var yearCell = row.Cell(1);
            if (!ReadInteger(yearCell, out var year)
                || year is < 1000 or > 9999
                || (yearCell.DataType == XLDataType.Text && yearCell.GetString().Trim().Length != 4))
                throw new BusinessException(
                    localization.ReturnMsg(
                        $"{ResourcePrefix}ExcelRow",
                        line,
                        localization.ReturnMsg($"{ResourcePrefix}ExcelYear")),
                    ResultStatus.SystemError);

            var userNo = row.Cell(2).GetString().Trim();
            if (userNo.Length == 0)
                throw new BusinessException(
                    localization.ReturnMsg(
                        $"{ResourcePrefix}ExcelRow",
                        line,
                        localization.ReturnMsg($"{ResourcePrefix}ExcelNumber")),
                    ResultStatus.SystemError);

            // 姓名、部门仅供填写人核对，人员身份只按在职工号匹配。
            if (!types.TryGetValue(row.Cell(5).GetString().Trim(), out var type))
                throw new BusinessException(
                    localization.ReturnMsg(
                        $"{ResourcePrefix}ExcelType",
                        line,
                        string.Join(", ", types.Keys)),
                    ResultStatus.SystemError);

            if (!ReadInteger(row.Cell(6), out var hours) || hours is < 0 or > MaxImportHours)
                throw new BusinessException(
                    localization.ReturnMsg(
                        $"{ResourcePrefix}ExcelRow",
                        line,
                        localization.ReturnMsg($"{ResourcePrefix}ExcelHours")),
                    ResultStatus.SystemError);
            rows.Add(new ImportRow(line, year, userNo, type, hours));
        }
        return rows;
    }

    private XLWorkbook OpenWorkbook(Stream stream)
    {
        try
        {
            stream.Position = 0;
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, true))
            {
                if (archive.Entries.Sum(entry => entry.Length) > MaxWorkbookBytes)
                    throw new BusinessException(
                        localization.ReturnMsg($"{ResourcePrefix}ExcelFile"),
                        ResultStatus.SystemError);
            }
            stream.Position = 0;
            return new XLWorkbook(stream);
        }
        catch (Exception ex) when (ex is not BusinessException and not OutOfMemoryException)
        {
            throw new BusinessException(
                localization.ReturnMsg($"{ResourcePrefix}ExcelFile"),
                ResultStatus.SystemError,
                innerException: ex);
        }
    }

    private static bool ReadInteger(IXLCell cell, out int value)
    {
        value = 0;
        if (cell.DataType == XLDataType.Number)
        {
            var number = cell.GetDouble();
            if (number < 0 || number > int.MaxValue || number != Math.Truncate(number))
                return false;
            value = (int)number;
            return true;
        }
        return cell.DataType == XLDataType.Text
               && int.TryParse(cell.GetString().Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private IXLWorksheet CreateSheet(XLWorkbook book, int count, string headerKey)
    {
        var sheet = book.AddWorksheet(localization.ReturnMsg($"{ResourcePrefix}ExcelTitle"));
        var headers = localization.ReturnMsg($"{ResourcePrefix}{headerKey}").Split('|');
        int[] widths = [14, 20, 28, 36, 24, 20, 20, 18, 22];
        for (var i = 0; i < count; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
            sheet.Column(i + 1).Width = widths[i];
        }
        var style = sheet.Range(1, 1, 1, count).Style;
        style.Font.Bold = true;
        style.Fill.BackgroundColor = XLColor.FromHtml(ExcelStyleHelper.StandardHeaderColor);
        style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        sheet.Row(1).Height = ExcelStyleHelper.StandardHeaderHeight;
        sheet.SheetView.FreezeRows(1);
        return sheet;
    }

    private static byte[] SaveWorkbook(XLWorkbook book)
    {
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }
}
