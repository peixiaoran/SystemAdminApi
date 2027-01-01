using ClosedXML.Excel;
using SystemAdmin.Common.Excel;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.HR.Reports.Dto;
using SystemAdmin.Model.HR.Reports.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Repository.HR.Reports;

namespace SystemAdmin.Service.HR.Reports;

public class StructureService(
    LocalizationService localization,
    Language language,
    StructureRepository structures)
{
    private const string ResourcePrefix = "HR.Reports.Structure.";

    /// <summary>
    /// 查询人员结构统计的筛选项（厂区与部门树）
    /// </summary>
    public async Task<Result<StructureFilterDto>> GetFilterOptions()
    {
        var departments = await structures.GetDepartments();
        var options = new StructureFilterDto
        {
            Sites = await BuildSites(departments),
            Departments = BuildDepartmentTree(departments)
        };
        return Result<StructureFilterDto>.Ok(options);
    }

    /// <summary>
    /// 按筛选条件统计人员结构
    /// </summary>
    public async Task<Result<StructureDto>> GetReport(GetStructureQuery filter)
    {
        var report = await BuildReport(filter);
        return Result<StructureDto>.Ok(report);
    }

    /// <summary>
    /// 导出人员结构统计 Excel
    /// </summary>
    public async Task<byte[]> ExportExcel(GetStructureQuery filter)
    {
        var report = await BuildReport(filter);
        using var book = new XLWorkbook();
        WriteSummarySheet(book, report);
        WriteDistributionSheet(book, "DimensionSite", report.BySite, report.Summary.TotalCount);
        WriteDistributionSheet(book, "DimensionDepartment", report.ByDepartment, report.Summary.TotalCount);
        WriteDistributionSheet(book, "DimensionPosition", report.ByPosition, report.Summary.TotalCount);
        WriteDistributionSheet(book, "DimensionLabor", report.ByLabor, report.Summary.TotalCount);
        WriteDistributionSheet(book, "DimensionNationality", report.ByNationality, report.Summary.TotalCount);
        WriteDistributionSheet(book, "DimensionTenure", report.ByTenure, report.Summary.TotalCount);
        WritePartTimeSheet(book, report.PartTimeUsers);
        return SaveWorkbook(book);
    }

    private async Task<StructureDto> BuildReport(GetStructureQuery filter)
    {
        var departments = await structures.GetDepartments();
        var positions = await structures.GetPositions();
        var siteDictionary = await structures.GetSiteDictionary();
        var departmentIds = ResolveDepartmentIds(departments, filter.DepartmentId);
        var users = await structures.GetUsers(filter.Site, filter.IsEmployed, departmentIds);
        var userIds = users.Select(user => user.UserId)
                           .Distinct()
                           .ToArray();
        var partTimeRows = await structures.GetPartTimeAssignments(userIds);
        var today = DateTime.Today;
        var maleCount = users.Count(user => user.Gender == 1);
        var femaleCount = users.Count(user => user.Gender == 2);
        var unknownGenderCount = users.Count - maleCount - femaleCount;

        return new StructureDto
        {
            Summary = new StructureSummaryDto
            {
                TotalCount = users.Count,
                MaleCount = maleCount,
                FemaleCount = femaleCount,
                UnknownGenderCount = unknownGenderCount,
                PartTimeCount = users.Count(user => user.IsPartTime == 1),
                AverageTenureYears = CalcAverageTenure(users, today)
            },
            BySite = BuildSiteDistribution(users, siteDictionary),
            ByDepartment = BuildDepartmentDistribution(users),
            ByPosition = BuildPositionDistribution(users),
            ByLabor = BuildLaborDistribution(users),
            ByNationality = BuildNationalityDistribution(users),
            ByTenure = BuildTenureDistribution(users, today),
            PartTimeUsers = BuildPartTimeAssignments(partTimeRows, users, departments, positions)
        };
    }

    private async Task<List<StructureDistributionItemDto>> BuildSites(List<DepartmentInfoEntity> departments)
    {
        var dictionary = await structures.GetSiteDictionary();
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
            sites.Add(BuildDistributionItem(dic.DicCode, LocalizeName(dic.DicNameCn, dic.DicNameEn, "SiteUnset"), 0));
        }
        foreach (var code in usedSites.OrderBy(site => site, StringComparer.OrdinalIgnoreCase))
            sites.Add(BuildDistributionItem(code, code, 0));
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

    private List<StructureDistributionItemDto> BuildSiteDistribution(List<StructureUserDto> users, List<DictionaryInfoEntity> siteDictionary)
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var dic in siteDictionary)
            names[dic.DicCode] = LocalizeName(dic.DicNameCn, dic.DicNameEn, "SiteUnset");
        return users.GroupBy(user => (user.DepartmentSite ?? string.Empty).Trim())
                    .Select(group =>
                    {
                        var name = group.Key.Length == 0
                            ? Msg("SiteUnset")
                            : names.GetValueOrDefault(group.Key, group.Key);
                        return BuildDistributionItem(group.Key, name, group.Count());
                    })
                    .OrderByDescending(item => item.Count)
                    .ThenBy(item => item.Name)
                    .ToList();
    }

    private List<StructureDistributionItemDto> BuildDepartmentDistribution(List<StructureUserDto> users)
    {
        return users.GroupBy(user => user.DepartmentId)
                    .Select(group =>
                    {
                        var first = group.First();
                        return new StructureDistributionItemDto
                        {
                            Code = group.Key.ToString(),
                            Name = LocalizeName(first.DepartmentNameCn, first.DepartmentNameEn, "DepartmentUnset"),
                            Count = group.Count()
                        };
                    })
                    .OrderByDescending(item => item.Count)
                    .ThenBy(item => item.Name)
                    .ToList();
    }

    private List<StructureDistributionItemDto> BuildPositionDistribution(List<StructureUserDto> users)
    {
        return users.GroupBy(user => new
                    {
                        Number = user.PositionNo ?? string.Empty,
                        Name = LocalizeName(user.PositionNameCn, user.PositionNameEn, "PositionUnset"),
                        Sort = user.PositionSortOrder ?? int.MaxValue
                    })
                    .OrderBy(group => group.Key.Sort)
                    .ThenBy(group => group.Key.Number)
                    .Select(group => new StructureDistributionItemDto
                    {
                        Code = group.Key.Number,
                        Name = group.Key.Name,
                        Count = group.Count()
                    })
                    .ToList();
    }

    private List<StructureDistributionItemDto> BuildLaborDistribution(List<StructureUserDto> users)
    {
        return users.GroupBy(user => LocalizeName(user.LaborNameCn, user.LaborNameEn, "LaborUnset"))
                    .Select(group => BuildDistributionItem(string.Empty, group.Key, group.Count()))
                    .OrderByDescending(item => item.Count)
                    .ThenBy(item => item.Name)
                    .ToList();
    }

    private List<StructureDistributionItemDto> BuildNationalityDistribution(List<StructureUserDto> users)
    {
        return users.GroupBy(user => LocalizeName(user.NationNameCn, user.NationNameEn, "NationalityUnset"))
                    .Select(group => BuildDistributionItem(string.Empty, group.Key, group.Count()))
                    .OrderByDescending(item => item.Count)
                    .ThenBy(item => item.Name)
                    .ToList();
    }

    private List<StructureDistributionItemDto> BuildTenureDistribution(List<StructureUserDto> users, DateTime today)
    {
        var tenures = users.Select(user => CalcTenureYears(user.HireDate, today))
                           .ToList();
        var buckets = new (string Key, decimal Min, decimal Max)[]
        {
            ("TenureUnder1", 0m, 1m),
            ("Tenure1To3", 1m, 3m),
            ("Tenure3To5", 3m, 5m),
            ("Tenure5To10", 5m, 10m),
            ("TenureOver10", 10m, decimal.MaxValue)
        };
        return buckets.Select(bucket => BuildDistributionItem(bucket.Key, Msg(bucket.Key), tenures.Count(years => years >= bucket.Min && years < bucket.Max)))
                      .ToList();
    }

    private List<PartTimeAssignmentDto> BuildPartTimeAssignments(
        List<PartTimeAssignmentRowDto> rows,
        List<StructureUserDto> users,
        List<DepartmentInfoEntity> departments,
        List<PositionInfoEntity> positions)
    {
        var userLookup = users.ToDictionary(user => user.UserId);
        var departmentLookup = departments.ToDictionary(dept => dept.DepartmentId);
        var positionLookup = positions.ToDictionary(position => position.PositionId);
        var result = new List<PartTimeAssignmentDto>();
        foreach (var row in rows)
        {
            var user = userLookup.GetValueOrDefault(row.UserId);
            if (user == null)
                continue;
            var department = departmentLookup.GetValueOrDefault(row.PartTimeDeptId);
            var position = positionLookup.GetValueOrDefault(row.PartTimePositionId);
            result.Add(new PartTimeAssignmentDto
            {
                UserNo = user.UserNo,
                UserName = language.IsChinese ? user.UserNameCn : user.UserNameEn,
                DepartmentName = LocalizeName(user.DepartmentNameCn, user.DepartmentNameEn, "DepartmentUnset"),
                PartTimeDepartmentName = department == null
                                             ? Msg("DepartmentUnset")
                                             : LocalizeName(department.DepartmentNameCn, department.DepartmentNameEn, "DepartmentUnset"),
                PartTimePositionName = position == null
                                           ? Msg("PositionUnset")
                                           : LocalizeName(position.PositionNameCn, position.PositionNameEn, "PositionUnset"),
                StartTime = row.StartTime,
                EndTime = row.EndTime
            });
        }
        return result.OrderBy(item => item.UserNo)
                     .ThenBy(item => item.StartTime)
                     .ToList();
    }

    private static StructureDistributionItemDto BuildDistributionItem(string code, string name, int count)
    {
        return new StructureDistributionItemDto
        {
            Code = code,
            Name = name,
            Count = count
        };
    }

    private static decimal CalcAverageTenure(List<StructureUserDto> users, DateTime today)
    {
        if (users.Count == 0)
            return 0m;
        var average = users.Average(user => CalcTenureYears(user.HireDate, today));
        return decimal.Round(average, 1, MidpointRounding.AwayFromZero);
    }

    private static decimal CalcTenureYears(DateTime hireDate, DateTime today)
    {
        var days = (today - hireDate.Date).TotalDays;
        if (days <= 0)
            return 0m;
        return (decimal)days / 365.25m;
    }

    private string LocalizeName(string? nameCn, string? nameEn, string fallbackKey)
    {
        var name = language.IsChinese ? nameCn : nameEn;
        if (!string.IsNullOrWhiteSpace(name))
            return name;
        name = language.IsChinese ? nameEn : nameCn;
        return string.IsNullOrWhiteSpace(name) ? Msg(fallbackKey) : name;
    }

    private string Msg(string key)
    {
        return localization.ReturnMsg($"{ResourcePrefix}{key}");
    }

    private void WriteSummarySheet(XLWorkbook book, StructureDto report)
    {
        var headers = Msg("ExcelSummaryHeaders").Split('|');
        var sheet = CreateSheet(book, Msg("ExcelSummaryTitle"), headers, [24d, 14d]);
        var rows = new (string Label, object Value)[]
        {
            (Msg("SummaryTotal"), report.Summary.TotalCount),
            (Msg("SummaryMale"), report.Summary.MaleCount),
            (Msg("SummaryFemale"), report.Summary.FemaleCount),
            (Msg("SummaryGenderUnknown"), report.Summary.UnknownGenderCount),
            (Msg("SummaryAverageTenure"), report.Summary.AverageTenureYears),
            (Msg("SummaryPartTime"), report.Summary.PartTimeCount)
        };
        var line = 1;
        foreach (var row in rows)
        {
            line++;
            sheet.Cell(line, 1).Value = row.Label;
            if (row.Value is decimal number)
            {
                sheet.Cell(line, 2).Value = number;
                sheet.Cell(line, 2).Style.NumberFormat.Format = "0.0";
            }
            else
            {
                sheet.Cell(line, 2).Value = Convert.ToInt32(row.Value);
            }
        }
        FinishSheet(sheet, line - 1, headers.Length);
        sheet.Range(2, 1, line, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
    }

    private void WriteDistributionSheet(XLWorkbook book, string titleKey, List<StructureDistributionItemDto> items, int total)
    {
        var headers = Msg("ExcelDistributionHeaders").Split('|');
        var sheet = CreateSheet(book, Msg(titleKey), headers, [32d, 12d, 12d]);
        var line = 1;
        foreach (var item in items)
        {
            line++;
            sheet.Cell(line, 1).Value = item.Name;
            sheet.Cell(line, 2).Value = item.Count;
            sheet.Cell(line, 3).Value = total == 0 ? 0m : decimal.Round((decimal)item.Count / total, 4);
            sheet.Cell(line, 3).Style.NumberFormat.Format = "0.00%";
        }
        FinishSheet(sheet, line - 1, headers.Length);
    }

    private void WritePartTimeSheet(XLWorkbook book, List<PartTimeAssignmentDto> items)
    {
        var headers = Msg("ExcelPartTimeHeaders").Split('|');
        var sheet = CreateSheet(book, Msg("ExcelPartTimeTitle"), headers, [14d, 14d, 26d, 26d, 18d, 14d, 14d]);
        var line = 1;
        foreach (var item in items)
        {
            line++;
            sheet.Cell(line, 1).Value = item.UserNo;
            sheet.Cell(line, 2).Value = item.UserName;
            sheet.Cell(line, 3).Value = item.DepartmentName;
            sheet.Cell(line, 4).Value = item.PartTimeDepartmentName;
            sheet.Cell(line, 5).Value = item.PartTimePositionName;
            sheet.Cell(line, 6).Value = item.StartTime;
            sheet.Cell(line, 7).Value = item.EndTime;
            sheet.Cell(line, 6).Style.DateFormat.Format = "yyyy-mm-dd";
            sheet.Cell(line, 7).Style.DateFormat.Format = "yyyy-mm-dd";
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
