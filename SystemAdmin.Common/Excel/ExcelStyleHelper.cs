using OfficeOpenXml;
using OfficeOpenXml.Style;
using System.Data;
using System.Drawing;
using System.Globalization;

namespace SystemAdmin.Common.Excel
{
    public class ExcelStyleHelper
    {
        /// <summary>
        /// Excel 列宽上限
        /// </summary>
        private const double MaxColumnWidth = 255;

        /// <summary>
        /// 生成样式用的临时工作表名
        /// </summary>
        private const string ScratchSheetName = "__excel_style";

        /// <summary>
        /// Excel表格数据填充-标准
        /// </summary>
        /// <param name="ws">目标工作表</param>
        /// <param name="dt">数据源，列名与 headers 的 key 一致</param>
        /// <param name="headers">表头，key 为数据列名，value 为显示文案</param>
        /// <param name="enableFilter">是否开启表头筛选</param>
        /// <param name="columnConfigs">列格式与对齐配置，可为 null</param>
        public static void ApplyStandardStyle(ExcelWorksheet ws, DataTable dt, Dictionary<string, string> headers, bool enableFilter, Dictionary<string, ExcelColumnConfig>? columnConfigs)
        {
            ArgumentNullException.ThrowIfNull(ws);
            ArgumentNullException.ThrowIfNull(dt);
            ArgumentNullException.ThrowIfNull(headers);

            int colCount = headers.Count;
            if (colCount == 0) return;

            int dataRowCount = dt.Rows.Count;
            int totalRowCount = dataRowCount + 1;

            // 列名与配置只解析一次，避免逐格循环里反复查字典和 DataColumnCollection
            var columns = new ColumnPlan[colCount];
            int index = 0;
            foreach (var header in headers)
            {
                var config = columnConfigs != null && columnConfigs.TryGetValue(header.Key, out var found) ? found : null;
                DataColumn? column = dt.Columns.Contains(header.Key) ? dt.Columns[header.Key] : null;

                columns[index] = new ColumnPlan
                {
                    Header = header.Value,
                    Ordinal = column?.Ordinal ?? -1,
                    Format = config?.Format,
                    IsText = config?.Format == "@",
                    Alignment = config?.Alignment,
                    Width = MeasureText(header.Value, bold: true),
                };
                index++;
            }

            // 表头和数据都整块写入：逐格赋值会为每个单元格创建 Range 对象，行数多时是主要开销
            var headerValues = new object[1, colCount];
            for (int i = 0; i < colCount; i++)
                headerValues[0, i] = columns[i].Header;
            ws.Cells[1, 1, 1, colCount].Value = headerValues;

            var widths = new double[colCount];
            for (int i = 0; i < colCount; i++)
                widths[i] = columns[i].Width;

            if (dataRowCount > 0)
            {
                var values = new object[dataRowCount, colCount];
                for (int rowIndex = 0; rowIndex < dataRowCount; rowIndex++)
                {
                    var row = dt.Rows[rowIndex];
                    for (int colIndex = 0; colIndex < colCount; colIndex++)
                    {
                        var column = columns[colIndex];
                        if (column.Ordinal < 0) continue;

                        var value = row[column.Ordinal];
                        if (value is null or DBNull) continue;

                        if (column.IsText)
                        {
                            // 文本列转成字符串写入，绕开 EPPlus 的类型推断，防止前导零丢失、长数字变科学计数
                            var text = value as string ?? value.ToString()!;
                            values[rowIndex, colIndex] = text;
                            // 到达宽度上限后不再逐格测量
                            if (widths[colIndex] < MaxColumnWidth)
                                widths[colIndex] = Math.Max(widths[colIndex], MeasureText(text));
                        }
                        else
                        {
                            values[rowIndex, colIndex] = value;
                            // 数值/日期列只测量到宽度上限即可，避免对每格做一次格式化
                            if (widths[colIndex] < MaxColumnWidth)
                                widths[colIndex] = Math.Max(widths[colIndex], MeasureText(FormatValue(value, column.Format)));
                        }
                    }
                }

                ws.Cells[2, 1, totalRowCount, colCount].Value = values;
            }

            // 逐属性设置样式会按属性各遍历一遍区域，十万行时可达数秒；
            // 这里先在临时工作表上生成表头/各列的完整样式，再用 StyleID 一次性赋给目标区域，
            // 样式仍通过正常 API 创建，保存时会正常写入样式表
            var (headerStyleId, dataStyleIds) = CreateStyleIds(ws, columns, dataRowCount > 0);

            ws.Cells[1, 1, 1, colCount].StyleID = headerStyleId;
            if (dataRowCount > 0)
            {
                for (int i = 0; i < colCount; i++)
                    ws.Cells[2, i + 1, totalRowCount, i + 1].StyleID = dataStyleIds[i];
            }

            // AutoFitColumns 会逐格测量字体，数据量大时耗时明显；这里按写入时统计的字符宽度估算，也不依赖 GDI
            ApplyColumnWidths(ws, widths);

            ws.Row(1).Height = 25;

            // 冻结
            ws.View.FreezePanes(2, 1);

            // 筛选范围要包含数据行，只覆盖表头行时数据不参与筛选
            if (enableFilter)
                ws.Cells[1, 1, totalRowCount, colCount].AutoFilter = true;
        }

        /// <summary>
        /// 在临时工作表上生成表头样式和各列数据样式，返回各自的 StyleID
        /// </summary>
        private static (int HeaderStyleId, int[] DataStyleIds) CreateStyleIds(ExcelWorksheet ws, ColumnPlan[] columns, bool hasData)
        {
            var workbook = ws.Workbook;
            int activeTab = workbook.View.ActiveTab;
            var scratch = workbook.Worksheets.Add(GetScratchSheetName(workbook));

            try
            {
                var headerCell = scratch.Cells[1, 1];
                ApplyHeaderStyle(headerCell);

                var dataStyleIds = new int[columns.Length];
                if (hasData)
                {
                    for (int i = 0; i < columns.Length; i++)
                    {
                        var cell = scratch.Cells[2, i + 1];
                        ApplyDataStyle(cell, columns[i]);
                        dataStyleIds[i] = cell.StyleID;
                    }
                }

                return (headerCell.StyleID, dataStyleIds);
            }
            finally
            {
                workbook.Worksheets.Delete(scratch);
                workbook.View.ActiveTab = activeTab;
            }
        }

        /// <summary>
        /// 表头样式：加粗、居中、浅灰底、细边框
        /// </summary>
        private static void ApplyHeaderStyle(ExcelRange cell)
        {
            var style = cell.Style;

            style.Font.Name = "微软雅黑";
            style.Font.Bold = true;
            style.Font.Color.SetColor(Color.Black);
            style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            style.VerticalAlignment = ExcelVerticalAlignment.Center;
            style.Fill.PatternType = ExcelFillStyle.Solid;
            style.Fill.BackgroundColor.SetColor(Color.LightGray);

            ApplyTableBorder(style);
        }

        /// <summary>
        /// 数据样式：按列配置对齐和数字格式，居中、细边框
        /// </summary>
        private static void ApplyDataStyle(ExcelRange cell, ColumnPlan column)
        {
            var style = cell.Style;

            style.Font.Name = "微软雅黑";
            style.VerticalAlignment = ExcelVerticalAlignment.Center;
            style.HorizontalAlignment = column.Alignment ?? ExcelHorizontalAlignment.Center;

            if (!string.IsNullOrEmpty(column.Format))
                style.Numberformat.Format = column.Format;

            ApplyTableBorder(style);
        }

        /// <summary>
        /// 四周细边框
        /// </summary>
        private static void ApplyTableBorder(ExcelStyle style)
        {
            style.Border.Top.Style =
            style.Border.Bottom.Style =
            style.Border.Left.Style =
            style.Border.Right.Style = ExcelBorderStyle.Thin;
        }

        /// <summary>
        /// 取一个未被占用的临时工作表名
        /// </summary>
        private static string GetScratchSheetName(ExcelWorkbook workbook)
        {
            var name = ScratchSheetName;
            int suffix = 0;
            while (workbook.Worksheets.Any(sheet => string.Equals(sheet.Name, name, StringComparison.OrdinalIgnoreCase)))
                name = $"{ScratchSheetName}_{++suffix}";

            return name;
        }

        /// <summary>
        /// 设置列宽：内容宽度不窄于工作表默认列宽，也不超过 Excel 上限
        /// </summary>
        private static void ApplyColumnWidths(ExcelWorksheet ws, double[] widths)
        {
            for (int i = 0; i < widths.Length; i++)
                ws.Column(i + 1).Width = Math.Clamp(widths[i], ws.DefaultColWidth, MaxColumnWidth);
        }

        /// <summary>
        /// 估算文本显示宽度（列宽单位），与 AutoFit 保存后的实测结果对齐：
        /// 微软雅黑 11 号全角字符约占 2.4 个单位（加粗约 2.5）、半角约占 1.35 个
        /// </summary>
        private static double MeasureText(string? text, bool bold = false)
        {
            if (string.IsNullOrEmpty(text)) return 0;

            double fullWidth = bold ? 2.5 : 2.37;
            double narrowWidth = 1.35;

            double width = 0.5;
            foreach (var ch in text)
                width += IsFullWidth(ch) ? fullWidth : narrowWidth;

            return width;
        }

        /// <summary>
        /// 是否为全角字符（CJK、韩文、全角标点等）
        /// </summary>
        private static bool IsFullWidth(char ch)
        {
            return ch >= 0x1100 && (
                ch <= 0x115F
                || ch is '\u2329' or '\u232A'
                || (ch >= 0x2E80 && ch <= 0xA4CF && ch != 0x303F)
                || (ch >= 0xAC00 && ch <= 0xD7A3)
                || (ch >= 0xF900 && ch <= 0xFAFF)
                || (ch >= 0xFE10 && ch <= 0xFE19)
                || (ch >= 0xFE30 && ch <= 0xFE6F)
                || (ch >= 0xFF00 && ch <= 0xFF60)
                || (ch >= 0xFFE0 && ch <= 0xFFE6));
        }

        /// <summary>
        /// 按列格式取显示文本，用于估算列宽；Excel 格式串与 .NET 格式串不完全等价
        /// （如 mm 在 Excel 表示月份、在 .NET 表示分钟），这里只求宽度接近，不追求逐字一致
        /// </summary>
        private static string FormatValue(object value, string? format)
        {
            if (string.IsNullOrEmpty(format))
                return value.ToString() ?? string.Empty;

            try
            {
                return value is IFormattable formattable
                    ? formattable.ToString(format, CultureInfo.InvariantCulture)
                    : value.ToString() ?? string.Empty;
            }
            catch (FormatException)
            {
                // Excel 专有格式串不是合法的 .NET 格式串，退回默认显示
                return value.ToString() ?? string.Empty;
            }
        }

        /// <summary>
        /// 单列的解析结果
        /// </summary>
        private sealed class ColumnPlan
        {
            public string Header = string.Empty;
            public int Ordinal;
            public string? Format;
            public bool IsText;
            public ExcelHorizontalAlignment? Alignment;
            public double Width;
        }
    }
}
