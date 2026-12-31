using OfficeOpenXml;
using SystemAdmin.Common.Excel;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Model.FormBusiness.FormOperate.Dto;
using SystemAdmin.Repository.FormBusiness.CompreQuery;
using System.Data;

namespace SystemAdmin.Service.FormBusiness.FormExport
{
    /// <summary>
    /// 综合查询结果导出 Excel
    /// </summary>
    public class FormQueryExcelService
    {
        private readonly BasicQueryRepository _basicQueryRepo;
        private readonly ReviewRecordQueryRepository _reviewRecordQueryRepo;
        private readonly AttachmentQueryRepository _attachmentQueryRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "FormBusiness.CompreQuery.FormQueryExcel_";

        public FormQueryExcelService(BasicQueryRepository basicQueryRepo, ReviewRecordQueryRepository reviewRecordQueryRepo, AttachmentQueryRepository attachmentQueryRepo, LocalizationService localization)
        {
            _basicQueryRepo = basicQueryRepo;
            _reviewRecordQueryRepo = reviewRecordQueryRepo;
            _attachmentQueryRepo = attachmentQueryRepo;
            _localization = localization;
        }

        /// <summary>
        /// 导出全部表单查询Excel
        /// </summary>
        public async Task<Result<FormPdfDto>> ExportFormQueryExcel(GetFormQueryPage getpage)
        {
            var dt = await _basicQueryRepo.GetFormQueryExcel(getpage);
            var title = Msg("Title");
            var excel = new FormPdfDto
            {
                FileName = $"{title}_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                FileStream = BuildFormQueryExcel(dt, title)
            };
            return Result<FormPdfDto>.Ok(excel);
        }

        /// <summary>
        /// 导出审批记录查询Excel
        /// </summary>
        public async Task<Result<FormPdfDto>> ExportReviewRecordQueryExcel(GetReviewRecordPage getpage)
        {
            var dt = await _reviewRecordQueryRepo.GetReviewRecordExcel(getpage);
            var title = Msg("ReviewRecordExcel", "Title");
            var headers = new Dictionary<string, string>
            {
                { "FormTypeName", Msg("ReviewRecordExcel", "FormTypeName") },
                { "FormNo", Msg("ReviewRecordExcel", "FormNo") },
                { "StepName", Msg("ReviewRecordExcel", "StepName") },
                { "ReviewTypeName", Msg("ReviewRecordExcel", "ReviewTypeName") },
                { "AppointmentTypeName", Msg("ReviewRecordExcel", "AppointmentTypeName") },
                { "ReviewResultName", Msg("ReviewRecordExcel", "ReviewResultName") },
                { "OriginalUserName", Msg("ReviewRecordExcel", "OriginalUserName") },
                { "OperationUserName", Msg("ReviewRecordExcel", "OperationUserName") },
                { "ReviewDateTime", Msg("ReviewRecordExcel", "ReviewDateTime") },
                { "Comment", Msg("ReviewRecordExcel", "Comment") },
            };
            var columnConfigs = new Dictionary<string, ExcelColumnConfig>
            {
                { "FormNo", ExcelColumnConfig.Text },
                { "ReviewDateTime", ExcelColumnConfig.DateTime },
            };
            var excel = new FormPdfDto
            {
                FileName = $"{title}_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                FileStream = BuildExcel(dt, title, headers, columnConfigs)
            };
            return Result<FormPdfDto>.Ok(excel);
        }

        /// <summary>
        /// 导出附件查询Excel
        /// </summary>
        public async Task<Result<FormPdfDto>> ExportAttachmentQueryExcel(GetAttachmentQueryPage getpage)
        {
            var dt = await _attachmentQueryRepo.GetAttachmentExcel(getpage);
            var title = Msg("AttachmentQueryExcel", "Title");
            var headers = new Dictionary<string, string>
            {
                { "AttachmentName", Msg("AttachmentQueryExcel", "AttachmentName") },
                { "AttachmentSize", Msg("AttachmentQueryExcel", "AttachmentSize") },
                { "FormTypeName", Msg("AttachmentQueryExcel", "FormTypeName") },
                { "FormNo", Msg("AttachmentQueryExcel", "FormNo") },
                { "ApplyUserName", Msg("AttachmentQueryExcel", "ApplyUserName") },
                { "UploadUserName", Msg("AttachmentQueryExcel", "UploadUserName") },
                { "CreatedDate", Msg("AttachmentQueryExcel", "CreatedDate") },
            };
            var columnConfigs = new Dictionary<string, ExcelColumnConfig>
            {
                { "FormNo", ExcelColumnConfig.Text },
                { "CreatedDate", ExcelColumnConfig.DateTime },
            };
            var excel = new FormPdfDto
            {
                FileName = $"{title}_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                FileStream = BuildExcel(dt, title, headers, columnConfigs)
            };
            return Result<FormPdfDto>.Ok(excel);
        }

        /// <summary>
        /// 组装全部表单查询Excel（字段参考 FormQueryDto）
        /// </summary>
        private MemoryStream BuildFormQueryExcel(DataTable dt, string sheetName)
        {
            ExcelPackage.License.SetNonCommercialPersonal("Your Name");

            using var package = new ExcelPackage();
            var ws = package.Workbook.Worksheets.Add(sheetName);

            var columnConfigs = new Dictionary<string, ExcelColumnConfig>
            {
                { "FormNo", ExcelColumnConfig.Text },// 表单单号，防前导零消失
                { "ApplicantDate", ExcelColumnConfig.Date },// 申请日期 yyyy/MM/dd
            };
            var headers = new Dictionary<string, string>
            {
                { "FormTypeName", Msg("FormTypeName") },
                { "FormNo", Msg("FormNo") },
                { "ApplicantDate", Msg("ApplicantDate") },
                { "FormStatusName", Msg("FormStatusName") },
                { "ApplyUserName", Msg("ApplyUserName") },
                { "ApplyUserDeptName", Msg("ApplyUserDeptName") },
            };

            ExcelStyleHelper.ApplyStandardStyle(ws, dt, headers, false, columnConfigs);
            package.Workbook.CalcMode = ExcelCalcMode.Manual;

            var stream = new MemoryStream(package.GetAsByteArray());
            stream.Position = 0;
            return stream;
        }

        private static MemoryStream BuildExcel(DataTable dt, string sheetName, Dictionary<string, string> headers, Dictionary<string, ExcelColumnConfig> columnConfigs)
        {
            ExcelPackage.License.SetNonCommercialPersonal("Your Name");

            using var package = new ExcelPackage();
            var ws = package.Workbook.Worksheets.Add(sheetName);

            ExcelStyleHelper.ApplyStandardStyle(ws, dt, headers, false, columnConfigs);
            package.Workbook.CalcMode = ExcelCalcMode.Manual;

            var stream = new MemoryStream(package.GetAsByteArray());
            stream.Position = 0;
            return stream;
        }

        private string Msg(string key)
        {
            return _localization.ReturnMsg($"{_this}{key}");
        }

        private string Msg(string prefix, string key)
        {
            return _localization.ReturnMsg($"FormBusiness.CompreQuery.{prefix}_{key}");
        }
    }
}
