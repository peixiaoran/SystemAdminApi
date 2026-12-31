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
        private readonly WorkflowMonitorRepository _workflowMonitorRepo;
        private readonly StatisticsReportRepository _statisticsReportRepo;
        private readonly AdvancedQueryRepository _advancedQueryRepo;
        private readonly HandoverRecordQueryRepository _handoverRecordQueryRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "FormBusiness.CompreQuery.FormQueryExcel_";

        public FormQueryExcelService(BasicQueryRepository basicQueryRepo, ReviewRecordQueryRepository reviewRecordQueryRepo, AttachmentQueryRepository attachmentQueryRepo, WorkflowMonitorRepository workflowMonitorRepo, StatisticsReportRepository statisticsReportRepo, AdvancedQueryRepository advancedQueryRepo, HandoverRecordQueryRepository handoverRecordQueryRepo, LocalizationService localization)
        {
            _basicQueryRepo = basicQueryRepo;
            _reviewRecordQueryRepo = reviewRecordQueryRepo;
            _attachmentQueryRepo = attachmentQueryRepo;
            _workflowMonitorRepo = workflowMonitorRepo;
            _statisticsReportRepo = statisticsReportRepo;
            _advancedQueryRepo = advancedQueryRepo;
            _handoverRecordQueryRepo = handoverRecordQueryRepo;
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
        /// 导出流程在途监控Excel
        /// </summary>
        public async Task<Result<FormPdfDto>> ExportWorkflowMonitorExcel(GetWorkflowMonitorPage getpage)
        {
            var dt = await _workflowMonitorRepo.GetWorkflowMonitorExcel(getpage);
            var title = Msg("WorkflowMonitorExcel", "Title");
            var headers = new Dictionary<string, string>
            {
                { "FormTypeName", Msg("WorkflowMonitorExcel", "FormTypeName") },
                { "FormNo", Msg("WorkflowMonitorExcel", "FormNo") },
                { "ApplyUserName", Msg("WorkflowMonitorExcel", "ApplyUserName") },
                { "ApplyUserDeptName", Msg("WorkflowMonitorExcel", "ApplyUserDeptName") },
                { "CreatedDate", Msg("WorkflowMonitorExcel", "CreatedDate") },
                { "StepName", Msg("WorkflowMonitorExcel", "StepName") },
                { "PendingUserName", Msg("WorkflowMonitorExcel", "PendingUserName") },
                { "StepStartTime", Msg("WorkflowMonitorExcel", "StepStartTime") },
            };
            var columnConfigs = new Dictionary<string, ExcelColumnConfig>
            {
                { "FormNo", ExcelColumnConfig.Text },
                { "CreatedDate", ExcelColumnConfig.DateTime },
                { "StepStartTime", ExcelColumnConfig.DateTime },
            };
            var excel = new FormPdfDto
            {
                FileName = $"{title}_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                FileStream = BuildExcel(dt, title, headers, columnConfigs)
            };
            return Result<FormPdfDto>.Ok(excel);
        }

        /// <summary>
        /// 导出高级组合查询Excel
        /// </summary>
        public async Task<Result<FormPdfDto>> ExportAdvancedQueryExcel(GetAdvancedQueryPage getpage)
        {
            var dt = await _advancedQueryRepo.GetAdvancedQueryExcel(getpage);
            var title = Msg("AdvancedQueryExcel", "Title");
            var excel = new FormPdfDto
            {
                FileName = $"{title}_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                FileStream = BuildFormQueryExcel(dt, title)
            };
            return Result<FormPdfDto>.Ok(excel);
        }

        /// <summary>
        /// 导出综合统计报表Excel
        /// </summary>
        public async Task<Result<FormPdfDto>> ExportStatisticsReportExcel(GetStatisticsReportQuery getquery)
        {
            var report = await _statisticsReportRepo.GetStatisticsReport(getquery);
            var dt = new DataTable();
            dt.Columns.Add("FormGroupName", typeof(string));
            dt.Columns.Add("FormTypeName", typeof(string));
            dt.Columns.Add("TotalCount", typeof(int));
            dt.Columns.Add("PendingSubmitCount", typeof(int));
            dt.Columns.Add("UnderReviewCount", typeof(int));
            dt.Columns.Add("RejectedCount", typeof(int));
            dt.Columns.Add("ApprovedCount", typeof(int));
            dt.Columns.Add("VoidedCount", typeof(int));
            foreach (var item in report.Items)
            {
                dt.Rows.Add(
                    item.FormGroupName,
                    item.FormTypeName,
                    item.TotalCount,
                    item.PendingSubmitCount,
                    item.UnderReviewCount,
                    item.RejectedCount,
                    item.ApprovedCount,
                    item.VoidedCount);
            }

            var title = Msg("StatisticsReportExcel", "Title");
            var headers = new Dictionary<string, string>
            {
                { "FormGroupName", Msg("StatisticsReportExcel", "FormGroupName") },
                { "FormTypeName", Msg("StatisticsReportExcel", "FormTypeName") },
                { "TotalCount", Msg("StatisticsReportExcel", "TotalCount") },
                { "PendingSubmitCount", Msg("StatisticsReportExcel", "PendingSubmitCount") },
                { "UnderReviewCount", Msg("StatisticsReportExcel", "UnderReviewCount") },
                { "RejectedCount", Msg("StatisticsReportExcel", "RejectedCount") },
                { "ApprovedCount", Msg("StatisticsReportExcel", "ApprovedCount") },
                { "VoidedCount", Msg("StatisticsReportExcel", "VoidedCount") },
            };
            var columnConfigs = new Dictionary<string, ExcelColumnConfig>
            {
                { "TotalCount", ExcelColumnConfig.Number },
                { "PendingSubmitCount", ExcelColumnConfig.Number },
                { "UnderReviewCount", ExcelColumnConfig.Number },
                { "RejectedCount", ExcelColumnConfig.Number },
                { "ApprovedCount", ExcelColumnConfig.Number },
                { "VoidedCount", ExcelColumnConfig.Number },
            };
            var excel = new FormPdfDto
            {
                FileName = $"{title}_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                FileStream = BuildExcel(dt, title, headers, columnConfigs)
            };
            return Result<FormPdfDto>.Ok(excel);
        }

        /// <summary>
        /// 导出审批交接记录查询Excel
        /// </summary>
        public async Task<Result<FormPdfDto>> ExportHandoverRecordExcel(GetHandoverRecordQuery getpage)
        {
            var dt = await _handoverRecordQueryRepo.GetHandoverRecordExcel(getpage);
            var title = Msg("HandoverRecordExcel", "Title");
            var headers = new Dictionary<string, string>
            {
                { "HandoverDate", Msg("HandoverRecordExcel", "HandoverDate") },
                { "KindName", Msg("HandoverRecordExcel", "KindName") },
                { "SourceUserNo", Msg("HandoverRecordExcel", "SourceUserNo") },
                { "SourceUserName", Msg("HandoverRecordExcel", "SourceUserName") },
                { "TargetUserNo", Msg("HandoverRecordExcel", "TargetUserNo") },
                { "TargetUserName", Msg("HandoverRecordExcel", "TargetUserName") },
                { "OperationUserNo", Msg("HandoverRecordExcel", "OperationUserNo") },
                { "OperationUserName", Msg("HandoverRecordExcel", "OperationUserName") },
                { "FormTypeName", Msg("HandoverRecordExcel", "FormTypeName") },
                { "FormNo", Msg("HandoverRecordExcel", "FormNo") },
                { "ApplyUserName", Msg("HandoverRecordExcel", "ApplyUserName") },
                { "ApplyUserDeptName", Msg("HandoverRecordExcel", "ApplyUserDeptName") },
                { "StepName", Msg("HandoverRecordExcel", "StepName") },
                { "ReviewModeName", Msg("HandoverRecordExcel", "ReviewModeName") },
            };
            var columnConfigs = new Dictionary<string, ExcelColumnConfig>
            {
                { "HandoverDate", ExcelColumnConfig.DateTime },
                { "FormNo", ExcelColumnConfig.Text },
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
