using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using SqlSugar;
using System.Drawing;
using System.Text.Json;
using SystemAdmin.Common.Enums.CustMat;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.CustMat.RollingForecast.Dto;
using SystemAdmin.Model.CustMat.RollingForecast.Entity;
using SystemAdmin.Model.CustMat.RollingForecast.Queries;
using SystemAdmin.Repository.CustMat.RollingForecast;

namespace SystemAdmin.Service.CustMat.RollingForecast
{
    public class FoWeeklyDetailService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<FoWeeklyDetailService> _logger;
        private readonly SqlSugarScope _db;
        private readonly FoWeeklyDetailRepository _foWeeklyDetailRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "CustMat.RollingForecast.FoWeeklyDetail";
        private readonly string _thisExcel = "CustMat.RollingForecast.FoWeeklyDetailExcel_";
        private readonly string _thisImport = "CustMat.RollingForecast.FoWeeklyDetailImport_";

        /// <summary>
        /// 固定列数，料号、品名
        /// </summary>
        private const int FixedColumnCount = 2;

        /// <summary>
        /// 按天展开的天数
        /// </summary>
        private const int DayCount = 21;

        /// <summary>
        /// 按周展开的周数
        /// </summary>
        private const int WeekCount = 13;

        public FoWeeklyDetailService(CurrentUser loginuser, ILogger<FoWeeklyDetailService> logger, SqlSugarScope db, FoWeeklyDetailRepository foWeeklyDetailRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _foWeeklyDetailRepo = foWeeklyDetailRepo;
            _localization = localization;
        }

        /// <summary>
        /// 查询预测版本分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<ForecastVersionDto>> GetForecastVersionPage(GetForecastVersionPage getPage)
        {
            try
            {
                return await _foWeeklyDetailRepo.GetForecastVersionPage(getPage);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return ResultPaged<ForecastVersionDto>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 查询预测周明细
        /// </summary>
        /// <param name="versionId"></param>
        /// <returns></returns>
        public async Task<Result<FoWeeklyDetailDto>> GetFoWeeklyDetail(string versionId)
        {
            try
            {
                var (version, periods, rows) = await BuildFoWeeklyDetailRows(long.Parse(versionId), withActualQty: true);
                if (version == null)
                    return Result<FoWeeklyDetailDto>.Failure(400, _localization.ReturnMsg($"{_this}VersionNotFound"));

                await FillQtyChangeRates(version, periods, rows);

                var result = new FoWeeklyDetailDto
                {
                    VersionId = version.VersionId,
                    VersionCode = version.VersionCode,
                    StartDate = version.StartDate.Date,
                    Periods = periods,
                    Rows = rows,
                };

                return Result<FoWeeklyDetailDto>.Ok(result, "");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return Result<FoWeeklyDetailDto>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 查询当前登录人在指定版本锁定时归档的预测周明细
        /// </summary>
        /// <param name="versionId"></param>
        /// <returns></returns>
        public async Task<Result<FoWeeklyDetailDto>> GetFoWeeklyArchiveDetail(string versionId)
        {
            try
            {
                var archive = await _foWeeklyDetailRepo.GetForecastWeeklyArchive(long.Parse(versionId), _loginuser.UserId);
                if (archive == null || string.IsNullOrEmpty(archive.ForecastDetail))
                    return Result<FoWeeklyDetailDto>.Failure(400, _localization.ReturnMsg($"{_this}ArchiveNotFound"));

                var result = JsonSerializer.Deserialize<FoWeeklyDetailDto>(archive.ForecastDetail);
                if (result == null)
                    return Result<FoWeeklyDetailDto>.Failure(400, _localization.ReturnMsg($"{_this}ArchiveNotFound"));

                return Result<FoWeeklyDetailDto>.Ok(result, "");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return Result<FoWeeklyDetailDto>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 导出预测周明细模板
        /// </summary>
        /// <param name="versionId"></param>
        /// <returns></returns>
        public async Task<(byte[] Bytes, string FileName)> GetFoWeeklyDetailTemplate(string versionId)
        {
            try
            {
                var (version, periods, rows) = await BuildFoWeeklyDetailRows(long.Parse(versionId), withActualQty: false);
                if (version == null)
                    return ([], string.Empty);

                await FillTemplateQtyFromPreviousVersion(version, periods, rows);

                ExcelPackage.License.SetNonCommercialPersonal("Your Name");
                using var package = new ExcelPackage();
                var ws = package.Workbook.Worksheets.Add(_localization.ReturnMsg($"{_thisExcel}Template"));
                WriteFoWeeklyDetailWorksheet(ws, periods, rows);

                package.Workbook.CalcMode = ExcelCalcMode.Manual;
                return (package.GetAsByteArray(), BuildExcelFileName("Template", version.VersionCode));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return ([], string.Empty);
            }
        }

        /// <summary>
        /// 导出预测周明细
        /// </summary>
        /// <param name="versionId"></param>
        /// <returns></returns>
        public async Task<(byte[] Bytes, string FileName)> GetFoWeeklyDetailExcel(string versionId)
        {
            try
            {
                var (version, periods, rows) = await BuildFoWeeklyDetailRows(long.Parse(versionId), withActualQty: true);
                if (version == null)
                    return ([], string.Empty);

                await FillQtyChangeRates(version, periods, rows);

                ExcelPackage.License.SetNonCommercialPersonal("Your Name");
                using var package = new ExcelPackage();
                var ws = package.Workbook.Worksheets.Add(_localization.ReturnMsg($"{_thisExcel}Export"));
                WriteFoWeeklyDetailExportWorksheet(ws, periods, rows);

                package.Workbook.CalcMode = ExcelCalcMode.Manual;
                return (package.GetAsByteArray(), BuildExcelFileName("Export", version.VersionCode));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return ([], string.Empty);
            }
        }

        /// <summary>
        /// 拼接导出文件名，版本编码存在时追加为后缀
        /// </summary>
        /// <param name="key"></param>
        /// <param name="versionCode"></param>
        /// <returns></returns>
        private string BuildExcelFileName(string key, string? versionCode)
        {
            var name = _localization.ReturnMsg($"{_thisExcel}{key}");
            return string.IsNullOrEmpty(versionCode) ? $"{name}.xlsx" : $"{name}_{versionCode}.xlsx";
        }

        /// <summary>
        /// 导入预测周明细
        /// </summary>
        /// <param name="versionId"></param>
        /// <param name="file"></param>
        /// <returns></returns>
        public async Task<Result<int>> ImportFoWeeklyDetail(string versionId, IFormFile file)
        {
            try
            {
                if (file == null || file.Length == 0)
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_thisImport}FileEmpty"));

                // EPPlus仅支持.xlsx，不支持旧版.xls
                if (!string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_thisImport}InvalidFileFormat"));

                var version = await _foWeeklyDetailRepo.GetForecastVersion(long.Parse(versionId));
                if (version == null)
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}VersionNotFound"));

                // 只有解锁状态的版本才允许上传周明细（预备/锁定状态均不可改数）
                if (version.Status != ForecastVersionStatus.Unlock.ToEnumString())
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_thisImport}VersionNotUnlock", args: new object?[] { version.VersionCode }));

                ExcelPackage.License.SetNonCommercialPersonal("Your Name");

                using var stream = file.OpenReadStream();
                using var package = new ExcelPackage(stream);

                // 是否有Sheet表
                if (package.Workbook.Worksheets.Count == 0)
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_thisImport}NoWorksheet"));

                var ws = package.Workbook.Worksheets[0];

                // 是否至少有一条数据
                if (ws.Dimension == null || ws.Dimension.End.Row < 2)
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_thisImport}NoData"));

                // 版本对应的完整周期列，21天+13周
                var periods = BuildPeriods(version.StartDate.Date);
                var expectedColCount = FixedColumnCount + periods.Count;
                var actualColCount = ws.Dimension.End.Column;
                if (actualColCount != expectedColCount)
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_thisImport}ColumnCountMismatch", expectedColCount, actualColCount));

                // 公司料号、品名列头校验，中英文均可
                var zhPartNumber = _localization.ReturnMsg($"{_thisExcel}PartNumber", "zh-CN");
                var enPartNumber = _localization.ReturnMsg($"{_thisExcel}PartNumber", "en-US");
                var partNumberHeader = ws.Cells[1, 1].Text?.Trim() ?? string.Empty;
                if (!IsHeaderMatch(partNumberHeader, zhPartNumber, enPartNumber))
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_thisImport}HeaderMismatch", 1, $"{zhPartNumber}/{enPartNumber}", partNumberHeader));

                var zhPartName = _localization.ReturnMsg($"{_thisExcel}PartName", "zh-CN");
                var enPartName = _localization.ReturnMsg($"{_thisExcel}PartName", "en-US");
                var partNameHeader = ws.Cells[1, 2].Text?.Trim() ?? string.Empty;
                if (!IsHeaderMatch(partNameHeader, zhPartName, enPartName))
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_thisImport}HeaderMismatch", 2, $"{zhPartName}/{enPartName}", partNameHeader));

                // 不通过原因逐条累积，最后一次性返回
                var errors = new List<string>();

                // 日期列头必须与版本周期一一对应
                for (int i = 0; i < periods.Count; i++)
                {
                    var col = FixedColumnCount + 1 + i;
                    var headerText = ws.Cells[1, col].Text?.Trim();
                    if (!DateTime.TryParse(headerText, out var headerDate) || headerDate.Date != periods[i].StartDate.Date)
                        errors.Add(_localization.ReturnMsg($"{_thisImport}DateHeaderMismatch", col, periods[i].StartDate.ToString("yyyy-MM-dd"), headerText ?? string.Empty));
                }

                // 单次遍历Excel单元格，缓存每行的料号与各周期数量，避免重复访问EPPlus单元格
                var fileRows = new List<(int Row, string PartNumber, decimal?[] Quantities, List<string> QtyErrors)>();
                for (var row = 2; row <= ws.Dimension.End.Row; row++)
                {
                    var partNumber = ws.Cells[row, 1].Text?.Trim() ?? string.Empty;
                    var quantities = new decimal?[periods.Count];
                    var qtyErrors = new List<string>();

                    for (int i = 0; i < periods.Count; i++)
                    {
                        var col = FixedColumnCount + 1 + i;
                        var cell = ws.Cells[row, col];
                        var rawValue = cell.Value;
                        if (rawValue == null || (rawValue is string text && string.IsNullOrWhiteSpace(text)))
                            continue;

                        decimal? qty = rawValue switch
                        {
                            decimal d => d,
                            double d => (decimal)d,
                            int n => n,
                            _ => decimal.TryParse(cell.Text?.Trim(), out var parsed) ? parsed : null,
                        };

                        if (qty == null)
                        {
                            qtyErrors.Add(_localization.ReturnMsg($"{_thisImport}QtyNotNumeric", row, col, cell.Text?.Trim() ?? string.Empty));
                            continue;
                        }

                        quantities[i] = qty;
                    }

                    fileRows.Add((row, partNumber, quantities, qtyErrors));
                }

                // 一次性查询文件中所有公司料号的有效性、以及是否已配置为当前登录人负责
                var distinctPartNumbers = fileRows
                    .Where(fileRow => !string.IsNullOrEmpty(fileRow.PartNumber))
                    .Select(fileRow => fileRow.PartNumber)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var validPartNumbers = new HashSet<string>(
                    await _foWeeklyDetailRepo.GetExistingCompanyNumbers(distinctPartNumbers),
                    StringComparer.OrdinalIgnoreCase);
                var assignedPartNumbers = new HashSet<string>(
                    await _foWeeklyDetailRepo.GetAssignedPartNumbers(distinctPartNumbers, _loginuser.UserId),
                    StringComparer.OrdinalIgnoreCase);

                // 以 公司料号+预测日期 为键去重，文件内重复时以后出现的为准
                var entityOfKey = new Dictionary<(string PartNumber, DateTime HorizonDays), ForecastWeeklyDetailEntity>();
                var now = DateTime.Now;

                foreach (var fileRow in fileRows)
                {
                    if (string.IsNullOrEmpty(fileRow.PartNumber))
                    {
                        errors.Add(_localization.ReturnMsg($"{_thisImport}PartNumberEmpty", fileRow.Row));
                        continue;
                    }

                    if (!validPartNumbers.Contains(fileRow.PartNumber))
                        errors.Add(_localization.ReturnMsg($"{_thisImport}PartNumberInvalid", fileRow.Row, fileRow.PartNumber));

                    if (!assignedPartNumbers.Contains(fileRow.PartNumber))
                        errors.Add(_localization.ReturnMsg($"{_thisImport}PartNumberNotAssigned", fileRow.Row, fileRow.PartNumber));

                    errors.AddRange(fileRow.QtyErrors);

                    for (int i = 0; i < periods.Count; i++)
                    {
                        if (fileRow.Quantities[i] is not decimal qty)
                            continue;

                        entityOfKey[(fileRow.PartNumber.ToUpperInvariant(), periods[i].StartDate.Date)] = new ForecastWeeklyDetailEntity
                        {
                            VersionId = version.VersionId,
                            PartNumber = fileRow.PartNumber,
                            HorizonDays = periods[i].StartDate.Date,
                            PeriodType = periods[i].PeriodType,
                            Qty = qty,
                            SalesUserId = _loginuser.UserId,
                            CreatedDate = now,
                        };
                    }
                }

                if (errors.Count > 0)
                    return Result<int>.Failure(400, string.Join("\n", errors));

                if (entityOfKey.Count == 0)
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_thisImport}NoData"));

                await _db.BeginTranAsync();

                // 事务内加锁复核版本状态
                if (await _foWeeklyDetailRepo.LockForecastVersionStatus(version.VersionId) != ForecastVersionStatus.Unlock.ToEnumString())
                {
                    await _db.RollbackTranAsync();
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_thisImport}VersionNotUnlock", args: new object?[] { version.VersionCode }));
                }

                // 一次性查出该版本下文件中这些料号已有的明细，内存中区分新增与修改
                var existingOfKey = new Dictionary<(string PartNumber, DateTime HorizonDays), ForecastWeeklyDetailEntity>();
                foreach (var existing in await _foWeeklyDetailRepo.GetForecastWeeklyDetails(version.VersionId, distinctPartNumbers))
                {
                    existingOfKey.TryAdd((existing.PartNumber.ToUpperInvariant(), existing.HorizonDays.Date), existing);
                }

                var toInsert = new List<ForecastWeeklyDetailEntity>();
                var toUpdate = new List<ForecastWeeklyDetailEntity>();
                foreach (var (key, entity) in entityOfKey)
                {
                    if (!existingOfKey.TryGetValue(key, out var existing))
                    {
                        toInsert.Add(entity);
                        continue;
                    }

                    // 数量与负责人均未变化的不再更新，减少写入量
                    if (existing.Qty == entity.Qty && existing.SalesUserId == entity.SalesUserId)
                        continue;

                    // 按库中实际存储的料号写回，保证匹配条件与库中一致
                    entity.PartNumber = existing.PartNumber;
                    entity.HorizonDays = existing.HorizonDays;
                    toUpdate.Add(entity);
                }

                await _foWeeklyDetailRepo.InsertForecastWeeklyDetailList(toInsert);
                await _foWeeklyDetailRepo.UpdateForecastWeeklyDetailList(toUpdate);
                await _db.CommitTranAsync();

                var count = entityOfKey.Count;
                return count >= 1
                        ? Result<int>.Ok(count, _localization.ReturnMsg($"{_thisImport}Success", count))
                        : Result<int>.Failure(500, _localization.ReturnMsg($"{_thisImport}NoData"));
            }
            catch (Exception ex)
            {
                await _db.RollbackTranAsync();
                _logger.LogError(ex, ex.Message);
                return Result<int>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 查询指定版本的周期列与料号行，可选择是否填充实际预测数量
        /// </summary>
        /// <param name="versionId"></param>
        /// <param name="withActualQty">true时按ForecastWeeklyDetail填充实际数量，false时数量固定为0</param>
        /// <returns></returns>
        private async Task<(ForecastVersionEntity? version, List<FoWeeklyPeriodDto> periods, List<FoWeeklyRowDto> rows)> BuildFoWeeklyDetailRows(long versionId, bool withActualQty)
        {
            var version = await _foWeeklyDetailRepo.GetForecastVersion(versionId);
            if (version == null)
                return (null, [], []);

            var periods = BuildPeriods(version.StartDate.Date);

            // 最新版本按人员料号对照查询，非最新版本直接取当时导入数据中的公司料号
            var rows = version.IsLatest == 1
                ? await _foWeeklyDetailRepo.GetSalesPartNumbers(_loginuser.UserId)
                : await _foWeeklyDetailRepo.GetImportedPartNumbers(version.VersionId, _loginuser.UserId);
            foreach (var row in rows)
            {
                row.Quantities = periods.ToDictionary(period => period.PeriodKey, period => 0m);
            }

            if (withActualQty && rows.Count > 0)
            {
                // 每个日期归属的列，用于把明细数量落到对应周期上
                var periodKeyOfDate = BuildPeriodKeyOfDate(periods);
                var rowOfPartNumber = rows.ToDictionary(row => row.PartNumber);

                var details = await _foWeeklyDetailRepo.GetForecastWeeklyDetails(version.VersionId, [.. rows.Select(row => row.PartNumber)]);
                foreach (var detail in details)
                {
                    if (!rowOfPartNumber.TryGetValue(detail.PartNumber, out var row))
                        continue;
                    if (!periodKeyOfDate.TryGetValue(detail.HorizonDays.Date, out var periodKey))
                        continue;
                    row.Quantities[periodKey] += detail.Qty;
                }
            }

            return (version, periods, rows);
        }

        /// <summary>
        /// 按料号填充本周/上周合计及环比变化百分比
        /// </summary>
        /// <param name="version"></param>
        /// <param name="periods"></param>
        /// <param name="rows"></param>
        private async Task FillQtyChangeRates(ForecastVersionEntity version, List<FoWeeklyPeriodDto> periods, List<FoWeeklyRowDto> rows)
        {
            if (rows.Count == 0)
                return;

            foreach (var row in rows)
            {
                row.CurrentTotal = row.Quantities.Values.Sum();
            }

            var previousVersion = await _foWeeklyDetailRepo.GetVersionByStartDate(version.StartDate.AddDays(-7));
            var previousDetails = previousVersion == null
                ? []
                : await _foWeeklyDetailRepo.GetForecastWeeklyDetails(previousVersion.VersionId, [.. rows.Select(row => row.PartNumber)]);
            var previousQtyOfPartNumber = previousDetails
                .GroupBy(detail => detail.PartNumber)
                .ToDictionary(group => group.Key, group => group.Sum(detail => detail.Qty));

            foreach (var row in rows)
            {
                var previousQty = previousQtyOfPartNumber.GetValueOrDefault(row.PartNumber, 0m);

                row.PreviousTotal = previousQty;
                row.TotalDiff = row.CurrentTotal - previousQty;
                row.TotalDiffRate = previousQty == 0 ? null : Math.Round(row.TotalDiff / previousQty * 100, 2);
            }
        }

        /// <summary>
        /// 用上一版本的预测数量按日期换算，预填充模板
        /// </summary>
        /// <param name="version"></param>
        /// <param name="periods"></param>
        /// <param name="rows"></param>
        private async Task FillTemplateQtyFromPreviousVersion(ForecastVersionEntity version, List<FoWeeklyPeriodDto> periods, List<FoWeeklyRowDto> rows)
        {
            if (rows.Count == 0)
                return;

            var previousVersion = await _foWeeklyDetailRepo.GetPreviousVersion(version.StartDate);
            if (previousVersion == null)
                return;

            var previousDetails = await _foWeeklyDetailRepo.GetForecastWeeklyDetails(previousVersion.VersionId, [.. rows.Select(row => row.PartNumber)]);
            if (previousDetails.Count == 0)
                return;

            var dayType = ForecastPeriodType.Day.ToEnumString();
            var weekType = ForecastPeriodType.Week.ToEnumString();

            var detailsByPartNumber = previousDetails.GroupBy(detail => detail.PartNumber)
                .ToDictionary(group => group.Key, group => group.ToList());

            foreach (var row in rows)
            {
                if (!detailsByPartNumber.TryGetValue(row.PartNumber, out var details))
                    continue;

                var dayQtyByDate = details.Where(detail => detail.PeriodType == dayType)
                    .ToDictionary(detail => detail.HorizonDays.Date, detail => detail.Qty);
                var weekQtyByStart = details.Where(detail => detail.PeriodType == weekType)
                    .ToDictionary(detail => detail.HorizonDays.Date, detail => detail.Qty);

                foreach (var period in periods)
                {
                    var primary = period.PeriodType == dayType ? dayQtyByDate : weekQtyByStart;
                    var fallback = period.PeriodType == dayType ? weekQtyByStart : dayQtyByDate;
                    row.Quantities[period.PeriodKey] = primary.TryGetValue(period.StartDate, out var qty) ? qty : fallback.GetValueOrDefault(period.StartDate);
                }
            }
        }

        /// <summary>
        /// 写入预测周明细模板工作表，列结构需与导入校验保持一致
        /// </summary>
        /// <param name="ws"></param>
        /// <param name="periods"></param>
        /// <param name="rows"></param>
        private void WriteFoWeeklyDetailWorksheet(ExcelWorksheet ws, List<FoWeeklyPeriodDto> periods, List<FoWeeklyRowDto> rows)
        {
            ws.Cells[1, 1].Value = _localization.ReturnMsg($"{_thisExcel}PartNumber");
            ws.Cells[1, 2].Value = _localization.ReturnMsg($"{_thisExcel}PartName");

            for (int i = 0; i < periods.Count; i++)
            {
                ws.Cells[1, FixedColumnCount + 1 + i].Value = periods[i].StartDate.ToString("yyyy-MM-dd");
            }

            for (int r = 0; r < rows.Count; r++)
            {
                int rowIndex = r + 2;
                ws.Cells[rowIndex, 1].Value = rows[r].PartNumber;
                ws.Cells[rowIndex, 2].Value = rows[r].PartName;
                for (int c = 0; c < periods.Count; c++)
                {
                    ws.Cells[rowIndex, FixedColumnCount + 1 + c].Value = rows[r].Quantities[periods[c].PeriodKey];
                }
            }

            int totalRows = rows.Count + 1;
            int totalCols = FixedColumnCount + periods.Count;

            ws.Cells[2, 1, totalRows, 1].Style.Numberformat.Format = "@";

            var headerRange = ws.Cells[1, 1, 1, totalCols];
            headerRange.Style.Font.Name = "微软雅黑";
            headerRange.Style.Font.Bold = true;
            headerRange.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            headerRange.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
            ws.Row(1).Height = 25;

            // 天、周日期列头分别用深绿、深黄底色区分
            for (int i = 0; i < periods.Count; i++)
            {
                var headerCell = ws.Cells[1, FixedColumnCount + 1 + i];
                headerCell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                headerCell.Style.Fill.BackgroundColor.SetColor(
                    periods[i].PeriodType == ForecastPeriodType.Day.ToEnumString()
                        ? ColorTranslator.FromHtml("#67c23a")
                        : ColorTranslator.FromHtml("#e6a23c"));
                headerCell.Style.Font.Color.SetColor(Color.White);
            }

            if (totalRows > 1)
            {
                var dataRange = ws.Cells[2, 1, totalRows, totalCols];
                dataRange.Style.Font.Name = "微软雅黑";
                dataRange.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                dataRange.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
            }

            var border = ws.Cells[1, 1, totalRows, totalCols].Style.Border;
            border.Top.Style = border.Bottom.Style = border.Left.Style = border.Right.Style = ExcelBorderStyle.Thin;

            ws.View.FreezePanes(2, FixedColumnCount + 1);
            if (ws.Dimension != null)
                ws.Cells[ws.Dimension.Address].AutoFitColumns();
        }

        /// <summary>
        /// 写入预测周明细导出工作表，含环比百分比
        /// </summary>
        /// <param name="ws"></param>
        /// <param name="periods"></param>
        /// <param name="rows"></param>
        private void WriteFoWeeklyDetailExportWorksheet(ExcelWorksheet ws, List<FoWeeklyPeriodDto> periods, List<FoWeeklyRowDto> rows)
        {
            const int exportFixedColumnCount = 7;

            ws.Cells[1, 1].Value = _localization.ReturnMsg($"{_thisExcel}Index");
            ws.Cells[1, 2].Value = _localization.ReturnMsg($"{_thisExcel}PartNumber");
            ws.Cells[1, 3].Value = _localization.ReturnMsg($"{_thisExcel}PartName");
            ws.Cells[1, 4].Value = _localization.ReturnMsg($"{_thisExcel}PreviousTotal");
            ws.Cells[1, 5].Value = _localization.ReturnMsg($"{_thisExcel}CurrentTotal");
            ws.Cells[1, 6].Value = _localization.ReturnMsg($"{_thisExcel}TotalDiff");
            ws.Cells[1, 7].Value = _localization.ReturnMsg($"{_thisExcel}TotalDiffRate");

            for (int i = 0; i < periods.Count; i++)
            {
                ws.Cells[1, exportFixedColumnCount + 1 + i].Value = periods[i].StartDate.ToString("yyyy-MM-dd");
            }

            for (int r = 0; r < rows.Count; r++)
            {
                int rowIndex = r + 2;
                var row = rows[r];
                ws.Cells[rowIndex, 1].Value = r + 1;
                ws.Cells[rowIndex, 2].Value = row.PartNumber;
                ws.Cells[rowIndex, 3].Value = row.PartName;
                ws.Cells[rowIndex, 4].Value = row.PreviousTotal;
                ws.Cells[rowIndex, 5].Value = row.CurrentTotal;
                ws.Cells[rowIndex, 6].Value = row.TotalDiff;
                SetChangeRateFontColor(ws.Cells[rowIndex, 6], row.TotalDiff);
                if (row.TotalDiffRate.HasValue)
                {
                    ws.Cells[rowIndex, 7].Value = row.TotalDiffRate.Value;
                    SetChangeRateFontColor(ws.Cells[rowIndex, 7], row.TotalDiffRate.Value);
                }
                for (int c = 0; c < periods.Count; c++)
                {
                    ws.Cells[rowIndex, exportFixedColumnCount + 1 + c].Value = row.Quantities[periods[c].PeriodKey];
                }
            }

            int totalRows = rows.Count + 1;
            int totalCols = exportFixedColumnCount + periods.Count;

            // 料号列按文本格式，避免被识别为数字
            ws.Cells[2, 2, totalRows, 2].Style.Numberformat.Format = "@";
            // 差异比例列已是百分数数值，追加%后缀显示，为空时留空
            ws.Cells[2, 7, totalRows, 7].Style.Numberformat.Format = "0.00\"%\"";

            var headerRange = ws.Cells[1, 1, 1, totalCols];
            headerRange.Style.Font.Name = "微软雅黑";
            headerRange.Style.Font.Bold = true;
            headerRange.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            headerRange.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
            ws.Row(1).Height = 25;

            // 天、周日期列头分别用深绿、深黄底色区分
            for (int i = 0; i < periods.Count; i++)
            {
                var headerCell = ws.Cells[1, exportFixedColumnCount + 1 + i];
                headerCell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                headerCell.Style.Fill.BackgroundColor.SetColor(
                    periods[i].PeriodType == ForecastPeriodType.Day.ToEnumString()
                        ? ColorTranslator.FromHtml("#67c23a")
                        : ColorTranslator.FromHtml("#e6a23c"));
                headerCell.Style.Font.Color.SetColor(Color.White);
            }

            if (totalRows > 1)
            {
                var dataRange = ws.Cells[2, 1, totalRows, totalCols];
                dataRange.Style.Font.Name = "微软雅黑";
                dataRange.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                dataRange.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
            }

            var border = ws.Cells[1, 1, totalRows, totalCols].Style.Border;
            border.Top.Style = border.Bottom.Style = border.Left.Style = border.Right.Style = ExcelBorderStyle.Thin;

            ws.View.FreezePanes(2, exportFixedColumnCount + 1);
            if (ws.Dimension != null)
                ws.Cells[ws.Dimension.Address].AutoFitColumns();
        }

        /// <summary>
        /// 按环比涨跌设置字体颜色：上涨为红色，下跌为绿色，持平不设置
        /// </summary>
        /// <param name="cell"></param>
        /// <param name="changeRate"></param>
        private static void SetChangeRateFontColor(ExcelRange cell, decimal changeRate)
        {
            if (changeRate > 0)
            {
                cell.Style.Font.Color.SetColor(ColorTranslator.FromHtml("#c0392b"));
            }
            else if (changeRate < 0)
            {
                cell.Style.Font.Color.SetColor(ColorTranslator.FromHtml("#1e7e34"));
            }
        }

        /// <summary>
        /// 判断列头是否匹配中文或英文名称
        /// </summary>
        /// <param name="actual"></param>
        /// <param name="zh"></param>
        /// <param name="en"></param>
        /// <returns></returns>
        private static bool IsHeaderMatch(string actual, string zh, string en)
        {
            var normalized = NormalizeHeader(actual);
            return normalized == NormalizeHeader(zh) || normalized == NormalizeHeader(en);
        }

        /// <summary>
        /// 去除空白并转大写，用于列头比对
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        private static string NormalizeHeader(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            return new string(value.Where(ch => !char.IsWhiteSpace(ch)).ToArray()).ToUpperInvariant();
        }

        /// <summary>
        /// 生成预测周明细的列，前21列按天，之后13列按周
        /// </summary>
        /// <param name="startDate"></param>
        /// <returns></returns>
        private static List<FoWeeklyPeriodDto> BuildPeriods(DateTime startDate)
        {
            var periods = new List<FoWeeklyPeriodDto>(DayCount + WeekCount);

            for (int i = 0; i < DayCount; i++)
            {
                var day = startDate.AddDays(i);
                periods.Add(new FoWeeklyPeriodDto
                {
                    PeriodKey = $"D{i + 1}",
                    PeriodType = ForecastPeriodType.Day.ToEnumString(),
                    StartDate = day,
                });
            }

            // 按天的部分结束后紧接着按周，版本开始日期为周一，因此每周仍以周一起算
            var weekStartDate = startDate.AddDays(DayCount);
            for (int i = 0; i < WeekCount; i++)
            {
                var monday = weekStartDate.AddDays(i * 7);
                periods.Add(new FoWeeklyPeriodDto
                {
                    PeriodKey = $"W{i + 1}",
                    PeriodType = ForecastPeriodType.Week.ToEnumString(),
                    StartDate = monday,
                });
            }

            return periods;
        }

        /// <summary>
        /// 生成日期到列标识的映射
        /// </summary>
        /// <param name="periods"></param>
        /// <returns></returns>
        private static Dictionary<DateTime, string> BuildPeriodKeyOfDate(List<FoWeeklyPeriodDto> periods)
        {
            return periods.ToDictionary(period => period.StartDate, period => period.PeriodKey);
        }
    }
}
