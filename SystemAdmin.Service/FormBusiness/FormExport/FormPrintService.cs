using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormOperate.Dto;
using SystemAdmin.Model.FormBusiness.Forms.DocumentCirculate.Dto;
using SystemAdmin.Model.FormBusiness.Forms.InformationRequest.Dto;
using SystemAdmin.Model.FormBusiness.Forms.LeaveCancell.Dto;
using SystemAdmin.Model.FormBusiness.Forms.OverseasTripApp.Dto;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Dto;
using SystemAdmin.Model.FormBusiness.Forms.SealApplication.Dto;
using SystemAdmin.Model.FormBusiness.Forms.SystemAccountRequest.Dto;
using SystemAdmin.Repository.FormBusiness.Forms;
using SystemAdmin.Repository.FormBusiness.Workflow;
using System.IO.Compression;

namespace SystemAdmin.Service.FormBusiness.FormExport
{
    /// <summary>
    /// 新表单需在 PrintFormPdf 的 switch 中按前缀登记
    /// </summary>
    public partial class FormPrintService
    {
        private readonly CurrentUser _loginuser;
        private readonly Language _lang;
        private readonly FormPermissionChecker _formChecker;
        private readonly LeaveRequestRepository _leaveRequestRepo;
        private readonly LeaveCancellRepository _leaveCancellRepo;
        private readonly DocumentCirculateRepository _documentCirculateRepo;
        private readonly OverseasTripAppRepository _overseasTripAppRepo;
        private readonly InformationRequestRepository _informationRequestRepo;
        private readonly SystemAccountRequestRepository _systemAccountRequestRepo;
        private readonly SealApplicationRepository _sealApplicationRepo;
        private readonly FormManager _formmanger;
        private readonly LocalizationService _localization;
        private readonly MinioService _minioService;
        private readonly string _this = "FormBusiness.FormOperate.FormPending";
        private readonly string _forms = "FormBusiness.Forms.";

        static FormPrintService()
        {
            QuestPDF.Settings.License = LicenseType.Community;
            QuestPDF.Settings.ThrowOnMissingTextGlyphs = false;
            RegisterChineseFont();
        }

        /// <summary>
        /// 按字体文件注册微软雅黑，避免家族名称识别差异
        /// </summary>
        private static void RegisterChineseFont()
        {
            var fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            if (string.IsNullOrEmpty(fontsDir))
                return;

            foreach (var file in Directory.EnumerateFiles(fontsDir, "msyh*.ttc"))
            {
                FontManager.RegisterFontFromFile(file);
            }
        }

        public FormPrintService(CurrentUser loginuser, Language lang, FormPermissionChecker formChecker, LeaveRequestRepository leaveRequestRepo, LeaveCancellRepository leaveCancellRepo, DocumentCirculateRepository documentCirculateRepo, OverseasTripAppRepository overseasTripAppRepo, InformationRequestRepository informationRequestRepo, SystemAccountRequestRepository systemAccountRequestRepo, SealApplicationRepository sealApplicationRepo, FormManager formmanger, LocalizationService localization, MinioService minioService)
        {
            _loginuser = loginuser;
            _lang = lang;
            _formChecker = formChecker;
            _leaveRequestRepo = leaveRequestRepo;
            _leaveCancellRepo = leaveCancellRepo;
            _documentCirculateRepo = documentCirculateRepo;
            _overseasTripAppRepo = overseasTripAppRepo;
            _informationRequestRepo = informationRequestRepo;
            _systemAccountRequestRepo = systemAccountRequestRepo;
            _sealApplicationRepo = sealApplicationRepo;
            _formmanger = formmanger;
            _localization = localization;
            _minioService = minioService;
        }

        /// <summary>
        /// 按表单前缀分发打印，支持可选权限校验
        /// </summary>
        public async Task<Result<FormPdfDto>> PrintFormPdf(string formId, bool checkPermission = true)
        {
            var id = long.Parse(formId);
            var prefix = await _formmanger.GetFormPrefix(id);

            return prefix switch
            {
                "LVR" => await PrintLeaveRequestPdf(id, checkPermission),
                "LCF" => await PrintLeaveCancellPdf(id, checkPermission),
                "DCS" => await PrintDocumentCirculatePdf(id, checkPermission),
                "TRV" => await PrintOverseasTripAppPdf(id, checkPermission),
                "INF" => await PrintInformationRequestPdf(id, checkPermission),
                "SAA" => await PrintSystemAccountRequestPdf(id, checkPermission),
                "SEA" => await PrintSealApplicationPdf(id, checkPermission),
                _ => Result<FormPdfDto>.Failure(400, _localization.ReturnMsg($"{_this}PrintNotSupport"))
            };
        }

        /// <summary>
        /// 导出表单：有附件打包为 zip，无附件仅返回 PDF
        /// </summary>
        public async Task<Result<FormPdfDto>> ExportForm(string formId, bool checkPermission = true)
        {
            var pdfResult = await PrintFormPdf(formId, checkPermission);
            if (pdfResult.Code != 200 || pdfResult.Data is null)
            {
                return pdfResult;
            }

            var zipStream = new MemoryStream();
            try
            {
                var attachments = await _formmanger.GetAttachmentList(long.Parse(formId));
                if (attachments.Count == 0)
                {
                    await zipStream.DisposeAsync();
                    return pdfResult;
                }

                var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create, leaveOpen: true))
                {
                    using (var pdfStream = pdfResult.Data.FileStream)
                    {
                        var pdfEntryName = GetUniqueZipEntryName(usedNames, Path.GetFileName(pdfResult.Data.FileName));
                        var pdfEntry = archive.CreateEntry(pdfEntryName, CompressionLevel.Optimal);
                        using var pdfEntryStream = pdfEntry.Open();
                        await pdfStream.CopyToAsync(pdfEntryStream);
                    }

                    foreach (var attachment in attachments)
                    {
                        var objectName = NormalizeObjectPath(attachment.AttachmentPath);
                        var attachmentName = GetAttachmentEntryName(attachment, objectName);

                        using var attachmentStream = await _minioService.DownloadFile(objectName);
                        var entry = archive.CreateEntry(GetUniqueZipEntryName(usedNames, attachmentName), CompressionLevel.Optimal);
                        using var entryStream = entry.Open();
                        await attachmentStream.CopyToAsync(entryStream);
                    }
                }

                zipStream.Position = 0;
                var zip = new FormPdfDto
                {
                    FileName = $"{Path.GetFileNameWithoutExtension(pdfResult.Data.FileName)}.zip",
                    FileStream = zipStream,
                    ContentType = "application/zip"
                };
                return Result<FormPdfDto>.Ok(zip);
            }
            catch
            {
                await zipStream.DisposeAsync();
                await pdfResult.Data.FileStream.DisposeAsync();
                throw;
            }
        }

        private static string NormalizeObjectPath(string path)
        {
            path = path.Trim();
            if (path.StartsWith("minio://", StringComparison.OrdinalIgnoreCase))
            {
                path = path["minio://".Length..];
            }
            return path.TrimStart('/');
        }

        private static string GetAttachmentEntryName(FormAttachmentDto attachment, string objectName)
        {
            var name = Path.GetFileName(attachment.AttachmentName);
            if (string.IsNullOrWhiteSpace(name))
            {
                name = Path.GetFileName(objectName);
            }
            return string.IsNullOrWhiteSpace(name) ? "attachment" : name;
        }

        /// <summary>
        /// 单个表单失败会跳过，不影响其余表单；全部失败才返回错误
        /// </summary>
        public async Task<Result<FormPdfDto>> PrintFormPdfBatch(List<string> formIds, bool checkPermission = true)
        {
            if (formIds is not { Count: > 0 })
            {
                return Result<FormPdfDto>.Failure(400, _localization.ReturnMsg($"{_this}BatchPrintNoFormIds"));
            }

            var zipStream = new MemoryStream();
            try
            {
                var successCount = 0;
                var usedFolderNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create, leaveOpen: true))
                {
                    foreach (var formId in formIds)
                    {
                        var result = await PrintFormPdf(formId, checkPermission);
                        if (result.Code != 200 || result.Data is null)
                        {
                            continue;
                        }

                        using var pdfStream = result.Data.FileStream;
                        var attachments = await _formmanger.GetAttachmentList(long.Parse(formId));
                        var folderName = GetUniqueZipEntryName(usedFolderNames, Path.GetFileNameWithoutExtension(result.Data.FileName));
                        var formNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                        var pdfName = GetUniqueZipEntryName(formNames, Path.GetFileName(result.Data.FileName));
                        var pdfEntry = archive.CreateEntry($"{folderName}/{pdfName}", CompressionLevel.Optimal);
                        using (var pdfEntryStream = pdfEntry.Open())
                        {
                            await pdfStream.CopyToAsync(pdfEntryStream);
                        }

                        foreach (var attachment in attachments)
                        {
                            var objectName = NormalizeObjectPath(attachment.AttachmentPath);
                            var attachmentName = GetUniqueZipEntryName(formNames, GetAttachmentEntryName(attachment, objectName));
                            using var attachmentStream = await _minioService.DownloadFile(objectName);
                            var attachmentEntry = archive.CreateEntry($"{folderName}/{attachmentName}", CompressionLevel.Optimal);
                            using var attachmentEntryStream = attachmentEntry.Open();
                            await attachmentStream.CopyToAsync(attachmentEntryStream);
                        }

                        successCount++;
                    }
                }

                if (successCount == 0)
                {
                    await zipStream.DisposeAsync();
                    return Result<FormPdfDto>.Failure(400, _localization.ReturnMsg($"{_this}BatchPrintAllFailed"));
                }

                zipStream.Position = 0;
                var pdf = new FormPdfDto
                {
                    FileName = $"{Msg("PdfBatchPrintFileName")}_{DateTime.Now:yyyyMMddHHmmss}.zip",
                    FileStream = zipStream
                };
                return Result<FormPdfDto>.Ok(pdf);
            }
            catch
            {
                await zipStream.DisposeAsync();
                throw;
            }
        }

        private static string GetUniqueZipEntryName(HashSet<string> usedNames, string fileName)
        {
            var name = fileName;
            var baseName = Path.GetFileNameWithoutExtension(fileName);
            var extension = Path.GetExtension(fileName);
            var index = 1;
            while (!usedNames.Add(name))
            {
                name = $"{baseName}({index++}){extension}";
            }
            return name;
        }

        #region 请假单PDF

        private async Task<Result<FormPdfDto>> PrintLeaveRequestPdf(long formId, bool checkPermission)
        {
            if (checkPermission && !await _formChecker.CanView(formId, "View"))
            {
                return Result<FormPdfDto>.Failure(400, _localization.ReturnMsg($"{_forms}NotCanView"));
            }

            var form = await _leaveRequestRepo.GetLeaveRequest(formId);
            form.Attachment = await _formmanger.GetAttachmentList(formId);
            form.ReviewRecord = await _formmanger.GetReviewRecordList(formId);
            form.StepFieldPermission = checkPermission
                ? await _formmanger.GetStepFieldPermissionList(formId, _loginuser.UserId)
                : [];

            var leaveTypeDics = await _leaveRequestRepo.GetLeaveTypeDictionary();
            var leaveTypeDic = leaveTypeDics.FirstOrDefault(dic => dic.DicCode == form.LeaveType);
            var leaveTypeName = _lang.Locale == "zh-CN" ? leaveTypeDic?.DicNameCn : leaveTypeDic?.DicNameEn;

            var pdf = new FormPdfDto
            {
                FileName = $"{Msg("PdfLeaveRequestTitle")}_{form.FormNo}.pdf",
                FileStream = BuildLeaveRequestPdf(form, leaveTypeName)
            };
            return Result<FormPdfDto>.Ok(pdf);
        }

        private MemoryStream BuildLeaveRequestPdf(Model.FormBusiness.Forms.LeaveRequest.Dto.LeaveRequestDto form, string? leaveTypeName)
        {
            var show = BuildFieldVisibility(form.StepFieldPermission);
            var document = Document.Create(container => container.Page(page =>
            {
                ConfigurePage(page);
                page.Content().Column(column =>
                {
                    ComposeTitle(column, Msg("PdfLeaveRequestTitle"));
                    FormGridRow(column, show, ("FormNo", "PdfGridFormNo", form.FormNo),
                        ("ApplyDate", "PdfApplicantDate", form.ApplicantDate.ToString("yyyy-MM-dd")));
                    FormGridRow(column, show, ("UserNo", "PdfUserNo", form.ApplicantUserNo),
                        ("UserName", "PdfUserName", form.ApplicantUserName),
                        ("Department", "PdfDepartment", form.ApplicantDeptName));

                    if (show("FormNo") || show("ApplyDate") || show("UserNo") || show("UserName") || show("Department"))
                        column.Item().EnsureSpace(42).PaddingVertical(7).LineHorizontal(0.6f).LineColor(BorderColor);

                    FormGridRow(column, show, ("LeaveType", "PdfLeaveType", leaveTypeName),
                        ("SelectAgent", "PdfAgentUser", form.AgentUserName));

                    ComposeLeaveTimeRow(column,
                        (show("LeavePeriod"), "PdfLeavePeriod", form.StartDateTime, form.EndDateTime),
                        (show("LeaveHours"), "PdfLeaveHours", form.LeaveHours ?? 0, EmphasizedColor));

                    if (show("LeaveReason"))
                        FormInput(column.Item().EnsureSpace(54).PaddingBottom(9), "PdfLeaveReason", form.LeaveReason, 44);
                    if (show("Upload"))
                        ComposeFormAttachments(column, "PdfAttachment", form.Attachment.Select(a => (a.AttachmentName, FormatAttachmentSize(a.AttachmentSize))));

                    column.Item().EnsureSpace(100).Column(review =>
                    {
                        review.Item().PaddingVertical(7).LineHorizontal(0.6f).LineColor(BorderColor);
                        ComposeReviewRecordTable(review, form.ReviewRecord, resultWeight: 1.5f);
                    });
                });
            }));
            return GeneratePdfStream(document);
        }

        private void ComposeLeaveTimeRow(ColumnDescriptor column,
            (bool Visible, string Label, DateTime? Start, DateTime? End) time,
            (bool Visible, string Label, decimal? Value, string Color) hours)
        {
            if (!time.Visible && !hours.Visible) return;

            FormLine(column).Row(row =>
            {
                row.Spacing(12);
                if (time.Visible)
                {
                    FormInputField(row.RelativeItem(), time.Label, c => c.Row(period =>
                    {
                        period.Spacing(4);
                        ComposeLeaveDateTime(period, time.Start);
                        period.AutoItem().AlignMiddle().Text("~").FontColor(MutedTextColor);
                        ComposeLeaveDateTime(period, time.End);
                    }));
                }
                if (hours.Visible)
                {
                    var labelWidth = time.Visible ? (_lang.IsEnglish ? 34 : 52) : FormInputLabelWidth;
                    FormInputField(row.ConstantItem(labelWidth + 66), hours.Label, c =>
                        FormInputBox(c, 19).Text(hours.Value?.ToString("0.00") ?? "")
                            .SemiBold().FontColor(hours.Color), labelWidth);
                }
            });
        }

        private static void ComposeLeaveDateTime(RowDescriptor row, DateTime? value)
        {
            FormInputBox(row.RelativeItem(1.3f), 19).Text(value?.ToString("yyyy-MM-dd") ?? "");
            FormInputBox(row.RelativeItem(), 19).Text(value?.ToString("HH:mm") ?? "");
        }

        #endregion

        #region 销假单PDF

        private async Task<Result<FormPdfDto>> PrintLeaveCancellPdf(long formId, bool checkPermission)
        {
            if (checkPermission && !await _formChecker.CanView(formId, "View"))
            {
                return Result<FormPdfDto>.Failure(400, _localization.ReturnMsg($"{_forms}NotCanView"));
            }

            var form = await _leaveCancellRepo.GetLeaveCancell(formId);
            form.ReviewRecord = await _formmanger.GetReviewRecordList(formId);
            form.StepFieldPermission = checkPermission
                ? await _formmanger.GetStepFieldPermissionList(formId, _loginuser.UserId)
                : [];

            var leaveRequest = form.LeaveRequestId.HasValue
                ? await _leaveCancellRepo.GetLeaveRequestDetail(form.LeaveRequestId.Value)
                : null;

            var pdf = new FormPdfDto
            {
                FileName = $"{Msg("PdfLeaveCancellTitle")}_{form.FormNo}.pdf",
                FileStream = BuildLeaveCancellPdf(form, leaveRequest)
            };
            return Result<FormPdfDto>.Ok(pdf);
        }

        private MemoryStream BuildLeaveCancellPdf(LeaveCancellDto form, LeaveRequestDetailDto? leaveRequest)
        {
            var show = BuildFieldVisibility(form.StepFieldPermission);

            var document = Document.Create(container => container.Page(page =>
            {
                ConfigurePage(page);
                page.Content().Column(column =>
                {
                    ComposeTitle(column, Msg("PdfLeaveCancellTitle"));
                    FormGridRow(column, show, ("FormNo", "PdfGridFormNo", form.FormNo),
                        ("ApplyDate", "PdfApplicantDate", form.ApplicantDate.ToString("yyyy-MM-dd")));
                    FormGridRow(column, show, ("UserNo", "PdfUserNo", form.ApplicantUserNo),
                        ("UserName", "PdfUserName", form.ApplicantUserName),
                        ("Department", "PdfDepartment", form.ApplicantDeptName));

                    if (show("FormNo") || show("ApplyDate") || show("UserNo") || show("UserName") || show("Department"))
                        column.Item().PaddingVertical(7).LineHorizontal(0.6f).LineColor(BorderColor);

                    if (show("LeaveRequestTable"))
                        ComposeLeaveRequestTable(column, form, leaveRequest);

                    ComposeLeaveTimeRow(column,
                        (show("TimePeriod"), "PdfCancellPeriod", form.StartDateTime, form.EndDateTime),
                        (show("Hour"), "PdfCancellHours", form.CancellHours, HighlightColor));

                    column.Item().EnsureSpace(100).Column(review =>
                    {
                        review.Item().PaddingVertical(7).LineHorizontal(0.6f).LineColor(BorderColor);
                        ComposeReviewRecordTable(review, form.ReviewRecord, resultWeight: 1.5f);
                    });
                });
            }));
            return GeneratePdfStream(document);
        }

        private void ComposeLeaveRequestTable(ColumnDescriptor column, LeaveCancellDto form, LeaveRequestDetailDto? detail)
        {
            FormInputField(FormLine(column).PaddingVertical(5), "PdfOriginalLeaveRequest", c => c.Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(98);
                    columns.ConstantColumn(82);
                    columns.RelativeColumn();
                    columns.ConstantColumn(54);
                });

                table.Header(header =>
                {
                    foreach (var key in new[] { "PdfLeaveRequestNo", "PdfLeaveType", "PdfLeavePeriod", "PdfLeaveRequestHours" })
                        header.Cell().Element(BodyCell).AlignCenter().Text(Msg(key)).SemiBold().FontColor(MutedTextColor);
                });

                if (detail == null && !form.LeaveRequestId.HasValue)
                {
                    table.Cell().ColumnSpan(4).Element(BodyCell).AlignCenter().Text(Msg("PdfNoData")).FontColor(MutedTextColor);
                    return;
                }

                var start = detail?.StartDateTime ?? form.LeaveStartDateTime;
                var end = detail?.EndDateTime ?? form.LeaveEndDateTime;
                var hours = detail?.LeaveHours ?? form.LeaveHours;
                var number = string.IsNullOrWhiteSpace(detail?.LeaveRequestNo) ? form.LeaveRequestNo : detail.LeaveRequestNo;
                var type = string.IsNullOrWhiteSpace(detail?.LeaveTypeName) ? detail?.LeaveType : detail.LeaveTypeName;

                table.Cell().Element(BodyCell).AlignCenter().Text(number ?? "");
                table.Cell().Element(BodyCell).AlignCenter().Text(type ?? "");
                table.Cell().Element(BodyCell).AlignCenter().Text($"{start?.ToString("yyyy-MM-dd HH:mm:ss") ?? "-"} ~ {end?.ToString("yyyy-MM-dd HH:mm:ss") ?? "-"}");
                table.Cell().Element(BodyCell).AlignCenter().Text(hours?.ToString("0.00") ?? "-").SemiBold();
            }));
        }

        #endregion

        #region 传签单PDF

        private async Task<Result<FormPdfDto>> PrintDocumentCirculatePdf(long formId, bool checkPermission)
        {
            if (checkPermission && !await _formChecker.CanView(formId, "View"))
            {
                return Result<FormPdfDto>.Failure(400, _localization.ReturnMsg($"{_forms}NotCanView"));
            }

            var form = await _documentCirculateRepo.GetDocumentCirculate(formId);
            form.Attachment = await _formmanger.GetAttachmentList(formId);
            form.AddReview = await _formmanger.GetAddReviewList(formId);
            form.ReviewRecord = await _formmanger.GetReviewRecordList(formId);
            form.StepFieldPermission = checkPermission
                ? await _formmanger.GetStepFieldPermissionList(formId, _loginuser.UserId)
                : [];

            var pdf = new FormPdfDto
            {
                FileName = $"{Msg("PdfDocumentCirculateTitle")}_{form.FormNo}.pdf",
                FileStream = BuildDocumentCirculatePdf(form)
            };
            return Result<FormPdfDto>.Ok(pdf);
        }

        private MemoryStream BuildDocumentCirculatePdf(DocumentCirculateDto form)
        {
            var show = BuildFieldVisibility(form.StepFieldPermission);
            var document = Document.Create(container => container.Page(page =>
            {
                ConfigurePage(page);
                page.Content().Column(column =>
                {
                    ComposeTitle(column, Msg("PdfDocumentCirculateTitle"));
                    FormGridRow(column, show, ("FormNo", "PdfGridFormNo", form.FormNo),
                        ("ApplyDate", "PdfApplicantDate", form.ApplicantDate.ToString("yyyy-MM-dd")));
                    FormGridRow(column, show, ("UserNo", "PdfUserNo", form.ApplicantUserNo),
                        ("UserName", "PdfUserName", form.ApplicantUserName),
                        ("Department", "PdfDepartment", form.ApplicantDeptName));

                    if (show("FormNo") || show("ApplyDate") || show("UserNo") || show("UserName") || show("Department"))
                        column.Item().EnsureSpace(42).PaddingVertical(7).LineHorizontal(0.6f).LineColor(BorderColor);

                    if (show("IssueDept"))
                        FormInput(FormLine(column), "PdfIssueDept", form.IssueDept);
                    if (show("CirculationPurpose"))
                        FormInput(FormLine(column), "PdfCirculationPurpose", form.CirculationPurpose, 56);
                    if (show("ContentSummary"))
                        ComposeHtmlFieldRow(column, "PdfContentSummary", form.ContentSummary, 116);

                    if (show("Upload") || form.Attachment.Count > 0)
                        ComposeFormAttachments(column, "PdfAttachment", form.Attachment.Select(a => (a.AttachmentName, FormatAttachmentSize(a.AttachmentSize))));
                    if (show("AddReview") && show("AddReivew"))
                        ComposeFixedReviewers(column, form.AddReview);
                    ComposeReviewRecordTable(column, form.ReviewRecord);
                });
            }));
            return GeneratePdfStream(document);
        }

        #endregion

        #region 出差单PDF

        private async Task<Result<FormPdfDto>> PrintOverseasTripAppPdf(long formId, bool checkPermission)
        {
            if (checkPermission && !await _formChecker.CanView(formId, "View"))
            {
                return Result<FormPdfDto>.Failure(400, _localization.ReturnMsg($"{_forms}NotCanView"));
            }

            var form = await _overseasTripAppRepo.GetOverseasTripApp(formId);
            form.Attachment = await _formmanger.GetAttachmentList(formId);
            form.AddReview = await _formmanger.GetAddReviewList(formId);
            form.ReviewRecord = await _formmanger.GetReviewRecordList(formId);
            form.StepFieldPermission = checkPermission
                ? await _formmanger.GetStepFieldPermissionList(formId, _loginuser.UserId)
                : [];

            var pdf = new FormPdfDto
            {
                FileName = $"{Msg("PdfOverseasTripTitle")}_{form.FormNo}.pdf",
                FileStream = BuildOverseasTripAppPdf(form)
            };
            return Result<FormPdfDto>.Ok(pdf);
        }

        private MemoryStream BuildOverseasTripAppPdf(OverseasTripAppDto form)
        {
            var show = BuildFieldVisibility(form.StepFieldPermission);
            static string? DisplayName(string? name, string? code) => string.IsNullOrWhiteSpace(name) ? code : name;

            var document = Document.Create(container => container.Page(page =>
            {
                ConfigurePage(page);
                page.Content().Column(column =>
                {
                    ComposeTitle(column, Msg("PdfOverseasTripTitle"));
                    FormGridRow(column, show, ("FormNo", "PdfGridFormNo", form.FormNo),
                        ("ApplyDate", "PdfApplicantDate", form.ApplicantDate.ToString("yyyy-MM-dd")));
                    FormGridRow(column, show, ("UserNo", "PdfUserNo", form.ApplicantUserNo),
                        ("UserName", "PdfUserName", form.ApplicantUserName),
                        ("Department", "PdfDepartment", form.ApplicantDeptName));

                    if (show("FormNo") || show("ApplyDate") || show("UserNo") || show("UserName") || show("Department"))
                        column.Item().EnsureSpace(42).PaddingVertical(7).LineHorizontal(0.6f).LineColor(BorderColor);

                    FormGridRow(column, show, ("DepartureSite", "PdfDepartureSite", DisplayName(form.DepartureSiteName, form.DepartureSite)),
                        ("DestinationSite", "PdfDestinationSite", DisplayName(form.DestinationSiteName, form.DestinationSite)));
                    if (show("TripReason"))
                        FormInput(FormLine(column), "PdfTripReason", form.TripReason, 56);

                    FormGridRow(column, show, ("OutboundTravel", "PdfOutboundTravel", DisplayName(form.OutboundTravelName, form.OutboundTravel)),
                        ("ReturnTravel", "PdfReturnTravel", DisplayName(form.ReturnTravelName, form.ReturnTravel)));
                    FormGridRow(column, show, ("StartDate", "PdfTripStartDate", form.StartDate?.ToString("yyyy-MM-dd")),
                        ("EndDate", "PdfTripEndDate", form.EndDate?.ToString("yyyy-MM-dd")),
                        ("Days", "PdfTripDays", form.Days?.ToString("0.##")));
                    if (show("JobDescription"))
                        FormInput(FormLine(column), "PdfJobDescription", form.JobDescription, 104);

                    if (show("Upload"))
                        ComposeFormAttachments(column, "PdfAttachment", form.Attachment.Select(a => (a.AttachmentName, $"{a.AttachmentSize} KB")));
                    if (show("AddReview") && show("AddReivew"))
                        ComposeFixedReviewers(column, form.AddReview);
                    ComposeReviewRecordTable(column, form.ReviewRecord);
                });
            }));
            return GeneratePdfStream(document);
        }

        #endregion

        #region 资讯需求单PDF

        private async Task<Result<FormPdfDto>> PrintInformationRequestPdf(long formId, bool checkPermission)
        {
            if (checkPermission && !await _formChecker.CanView(formId, "View"))
            {
                return Result<FormPdfDto>.Failure(400, _localization.ReturnMsg($"{_forms}NotCanView"));
            }

            var form = await _informationRequestRepo.GetInformationRequest(formId);
            form.Attachment = await _formmanger.GetAttachmentList(formId);
            form.AddReview = await _formmanger.GetAddReviewList(formId);
            form.ReviewRecord = await _formmanger.GetReviewRecordList(formId);
            form.StepFieldPermission = checkPermission
                ? await _formmanger.GetStepFieldPermissionList(formId, _loginuser.UserId)
                : [];

            var pdf = new FormPdfDto
            {
                FileName = $"{Msg("PdfInformationRequestTitle")}_{form.FormNo}.pdf",
                FileStream = BuildInformationRequestPdf(form)
            };
            return Result<FormPdfDto>.Ok(pdf);
        }

        private MemoryStream BuildInformationRequestPdf(InformationRequestDto form)
        {
            var show = BuildFieldVisibility(form.StepFieldPermission);
            var document = Document.Create(container => container.Page(page =>
            {
                ConfigurePage(page);
                page.Content().Column(column =>
                {
                    ComposeTitle(column, Msg("PdfInformationRequestTitle"));
                    FormGridRow(column, show, ("FormNo", "PdfGridFormNo", form.FormNo),
                        ("ApplyDate", "PdfApplicantDate", form.ApplicantDate.ToString("yyyy-MM-dd")));
                    FormGridRow(column, show, ("UserNo", "PdfUserNo", form.ApplicantUserNo),
                        ("UserName", "PdfUserName", form.ApplicantUserName),
                        ("Department", "PdfDepartment", form.ApplicantDeptName));

                    if (show("FormNo") || show("ApplyDate") || show("UserNo") || show("UserName") || show("Department"))
                        column.Item().PaddingVertical(7).LineHorizontal(0.6f).LineColor(BorderColor);

                    var category = string.IsNullOrWhiteSpace(form.CategoryName) ? form.Category : form.CategoryName;
                    FormGridRow(column, show, ("Category", "PdfCategory", category),
                        ("EstimatedDays", "PdfEstimatedDays", form.EstimatedDays?.ToString("0.##")));

                    if (show("CurrentSituation"))
                        FormInput(column.Item().EnsureSpace(66).PaddingBottom(9), "PdfCurrentSituation", form.CurrentSituation, 56);
                    if (show("Expectations"))
                        FormInput(column.Item().EnsureSpace(66).PaddingBottom(9), "PdfExpectations", form.Expectations, 56);
                    if (show("Upload"))
                        ComposeFormAttachments(column, "PdfAttachment", form.Attachment.Select(a => (a.AttachmentName, FormatAttachmentSize(a.AttachmentSize))));
                    if (show("AddReview") && show("AddReivew"))
                        ComposeFixedReviewers(column, form.AddReview);
                    if (show("Rating"))
                        ComposeRatingRow(column, form.Rating ?? 0);

                    column.Item().EnsureSpace(100).Column(review =>
                    {
                        review.Item().PaddingVertical(7).LineHorizontal(0.6f).LineColor(BorderColor);
                        ComposeReviewRecordTable(review, form.ReviewRecord, resultWeight: 1.5f);
                    });
                });
            }));
            return GeneratePdfStream(document);
        }

        private void ComposeRatingRow(ColumnDescriptor column, int rating)
        {
            FormInputField(FormLine(column), "PdfRating", c => c.Row(row =>
            {
                row.AutoItem().Text(text => AppendRatingStars(text, rating, 13));
                row.RelativeItem().PaddingLeft(6).AlignMiddle().Text(RatingLabel(rating));
            }));
        }

        private void AppendRatingStars(TextDescriptor text, int rating, float fontSize)
        {
            for (var i = 1; i <= 5; i++)
            {
                text.Span(i <= rating ? "★" : "☆")
                    .FontSize(fontSize)
                    .FontColor(i <= rating ? RatingStarColor : MutedTextColor);
                if (i < 5) text.Span(" ");
            }
        }

        private string RatingLabel(int rating) => rating switch
        {
            1 => Msg("PdfRatingVeryPoor"),
            2 => Msg("PdfRatingPoor"),
            3 => Msg("PdfRatingAverage"),
            4 => Msg("PdfRatingGood"),
            5 => Msg("PdfRatingExcellent"),
            _ => string.Empty
        };

        #endregion

        #region 用印申请单PDF

        private async Task<Result<FormPdfDto>> PrintSealApplicationPdf(long formId, bool checkPermission)
        {
            if (checkPermission && !await _formChecker.CanView(formId, "View"))
            {
                return Result<FormPdfDto>.Failure(400, _localization.ReturnMsg($"{_forms}NotCanView"));
            }

            var form = await _sealApplicationRepo.GetSealApplication(formId);
            if (form == null)
            {
                return Result<FormPdfDto>.Failure(400, _localization.ReturnMsg($"{_forms}NotCanView"));
            }

            form.Attachment = await _formmanger.GetAttachmentList(formId);
            form.CustodianAttachment = await _sealApplicationRepo.GetCustodianAttachmentList(formId);
            form.AddReview = await _formmanger.GetAddReviewList(formId);
            form.ReviewRecord = await _formmanger.GetReviewRecordList(formId);
            form.StepFieldPermission = checkPermission
                ? await _formmanger.GetStepFieldPermissionList(formId, _loginuser.UserId)
                : [];

            var pdf = new FormPdfDto
            {
                FileName = $"{Msg("PdfSealApplicationTitle")}_{form.FormNo}.pdf",
                FileStream = BuildSealApplicationPdf(form)
            };
            return Result<FormPdfDto>.Ok(pdf);
        }

        private MemoryStream BuildSealApplicationPdf(SealApplicationDto form)
        {
            var show = form.CurrentStepId == null
                ? new Func<string, bool>(_ => true)
                : BuildFieldVisibility(form.StepFieldPermission);
            var document = Document.Create(container => container.Page(page =>
            {
                ConfigurePage(page);
                page.Content().Column(column =>
                {
                    ComposeTitle(column, Msg("PdfSealApplicationTitle"));
                    ComposeSealDetails(column, form, show);
                    ComposeSealPurpose(column, form, show);
                    if (form.IsContract == true && show("ContractContent"))
                    {
                        ComposeSealContract(column, form);
                    }
                    if (show("RequiredDocs"))
                    {
                        SealChoices(column, "PdfRequiredDocs", 5,
                            ("PdfReqDocContract", form.ReqDocContract), ("PdfReqDocSpec", form.ReqDocSpec),
                            ("PdfReqDocQuotation", form.ReqDocQuotation), ("PdfReqDocAcceptance", form.ReqDocAcceptance),
                            ("PdfReqDocOther", form.ReqDocOther));
                    }
                    if (show("LegalConfirm"))
                    {
                        ComposeSealLegal(column, form);
                    }
                    if (show("Upload") || form.Attachment.Count > 0)
                    {
                        ComposeFormAttachments(column, "PdfAttachment", form.Attachment.Select(a => (a.AttachmentName, FormatAttachmentSize(a.AttachmentSize))));
                    }
                    if ((show("UploadCustodian") || show("DownloadCustodian")) &&
                        (form.CurrentStepId == null || form.IsCustodianStep || form.CustodianAttachment.Count > 0))
                    {
                        ComposeFormAttachments(column, "PdfSealCustodianAttachments", form.CustodianAttachment.Select(a => (a.AttachmentName, FormatAttachmentSize(a.AttachmentSize))));
                    }
                    if (show("AddReview") && show("AddReivew"))
                    {
                        ComposeFixedReviewers(column, form.AddReview);
                    }
                    ComposeReviewRecordTable(column, form.ReviewRecord);
                });
            }));
            return GeneratePdfStream(document);
        }

        private void ComposeSealDetails(ColumnDescriptor column, SealApplicationDto form, Func<string, bool> show)
        {
            if (show("FormNo") || show("ApplyDate"))
            {
                FormLine(column).Row(row =>
                {
                    row.Spacing(10);
                    if (show("FormNo")) FormInput(row.RelativeItem(), "PdfFormNo", form.FormNo);
                    if (show("ApplyDate")) FormInput(row.RelativeItem(), "PdfApplicantDate", form.ApplicantDate.ToString("yyyy-MM-dd"));
                    row.RelativeItem();
                });
            }
            if (show("UserNo") || show("UserName") || show("Department"))
            {
                FormLine(column).Row(row =>
                {
                    row.Spacing(10);
                    if (show("UserNo")) FormInput(row.RelativeItem(), "PdfSealUserNo", form.ApplicantUserNo);
                    if (show("UserName")) FormInput(row.RelativeItem(), "PdfSealUserName", form.ApplicantUserName);
                    if (show("Department")) FormInput(row.RelativeItem(), "PdfSealDepartment", form.ApplicantDeptName);
                });
            }
            if (show("SealCompany") || show("SealDocName") || show("SealCategory"))
            {
                column.Item().EnsureSpace(42).PaddingVertical(7).LineHorizontal(0.6f).LineColor(BorderColor);
            }
            if (show("SealCompany"))
            {
                FormLine(column).Row(row =>
                {
                    row.Spacing(10);
                    FormInput(row.RelativeItem(2), "PdfSealCompany", string.IsNullOrWhiteSpace(form.SealCompanyName) ? form.SealCompany : form.SealCompanyName);
                    row.RelativeItem();
                });
            }
            if (show("SealDocName")) FormInput(FormLine(column), "PdfSealDocName", form.SealDocName, 42);
            if (show("SealCategory"))
            {
                SealChoices(column, "PdfSealCategory", 3,
                    ("PdfSealOfficial", form.SealOfficial), ("PdfSealStamp", form.SealStamp),
                    ("PdfSealSigningBar", form.SealSigningBar), ("PdfSealContractSeal", form.SealContract),
                    ("PdfSealOther", form.SealOther));
                if (form.SealOther) FormInput(FormLine(column), "PdfSealOtherDesc", form.SealOtherDesc);
            }
        }

        private void ComposeSealPurpose(ColumnDescriptor column, SealApplicationDto form, Func<string, bool> show)
        {
            var contract = form.IsContract == true;
            var supplier = contract && (form.ContractTypeFixedAsset || form.ContractTypeContracting);
            var location = contract && show("SealLocation");
            SealDivider(column, "PdfSealPurpose");
            if (show("Counterparty")) FormInput(FormLine(column), "PdfCounterparty", form.Counterparty, 30);
            if (show("SealReason")) FormInput(FormLine(column), "PdfSealReason", form.SealReason, 30);
            if (show("IsContract") || location)
            {
                FormLine(column).Row(row =>
                {
                    row.Spacing(10);
                    if (show("IsContract"))
                        FormInputField(row.RelativeItem(), "PdfIsContract", c => SealYesNo(c, form.IsContract));
                    if (location)
                        FormInputField(row.RelativeItem(), "PdfSealLocation", c => SealOptions(c, 2, false,
                            ("PdfSealLocationLocal", form.SealLocationLocal), ("PdfSealLocationTaipei", form.SealLocationTaipei)));
                    if (!location || !show("IsContract")) row.RelativeItem();
                });
            }
            if (contract && show("ContractType"))
            {
                SealChoices(column, "PdfContractType", 3,
                    ("PdfContractTypeConfidential", form.ContractTypeConfidential), ("PdfContractTypeSales", form.ContractTypeSales),
                    ("PdfContractTypeLease", form.ContractTypeLease), ("PdfContractTypeMaintenance", form.ContractTypeMaintenance),
                    ("PdfContractTypeFixedAsset", form.ContractTypeFixedAsset), ("PdfContractTypeContracting", form.ContractTypeContracting),
                    ("PdfContractTypeLabor", form.ContractTypeLabor), ("PdfContractTypeSupplier", form.ContractTypeSupplier),
                    ("PdfContractTypeOther", form.ContractTypeOther));
            }
            if (form.IsContract == false && show("NonContractType"))
            {
                SealChoices(column, "PdfNonContractType", 3,
                    ("PdfNonContractAcceptance", form.NonContractAcceptance), ("PdfNonContractCustoms", form.NonContractCustoms),
                    ("PdfNonContractPacking", form.NonContractPacking), ("PdfNonContractInvoice", form.NonContractInvoice),
                    ("PdfNonContractStatement", form.NonContractStatement), ("PdfNonContractOther", form.NonContractOther));
            }
            if (supplier && (show("SupplierCode") || show("PurchaseOrderNo")))
            {
                FormLine(column).Row(row =>
                {
                    row.Spacing(10);
                    if (show("SupplierCode")) FormInput(row.RelativeItem(), "PdfSupplierCode", form.SupplierCode);
                    if (show("PurchaseOrderNo")) FormInput(row.RelativeItem(), "PdfPurchaseOrderNo", form.PurchaseOrderNo);
                    if (!show("SupplierCode") || !show("PurchaseOrderNo")) row.RelativeItem();
                });
            }
            if ((contract && show("LegalNo")) || show("VoidOrderNo"))
            {
                FormLine(column).Row(row =>
                {
                    row.Spacing(10);
                    if (contract && show("LegalNo")) FormInput(row.RelativeItem(), "PdfLegalNo", form.LegalNo);
                    if (show("VoidOrderNo")) FormInput(row.RelativeItem(), "PdfVoidOrderNo", form.VoidOrderNo);
                    if (!contract || !show("LegalNo") || !show("VoidOrderNo")) row.RelativeItem();
                });
            }
        }

        private void ComposeSealContract(ColumnDescriptor column, SealApplicationDto form)
        {
            string Amount(decimal? value) => value.HasValue
                ? value.Value.ToString("#,##0.############################", System.Globalization.CultureInfo.InvariantCulture) + " " + Msg("PdfSealCurrencyUnit")
                : string.Empty;
            SealDivider(column, "PdfSealContractContent");
            FormInput(FormLine(column), "PdfContractSubject", form.ContractSubject, 30);
            FormLine(column).Row(row =>
            {
                row.Spacing(10);
                var years = string.IsNullOrWhiteSpace(form.ContractYears) ? "" : $"{form.ContractYears} {Msg("PdfSealYearUnit")}";
                var period = form.ContractStartDate == null && form.ContractEndDate == null
                    ? "" : $"{form.ContractStartDate:yyyy-MM-dd} ~ {form.ContractEndDate:yyyy-MM-dd}";
                FormInput(row.RelativeItem(), "PdfContractYears", years);
                FormInput(row.RelativeItem(2), "PdfContractPeriod", period);
            });
            FormLine(column).Row(row =>
            {
                row.Spacing(10);
                FormInput(row.RelativeItem(), "PdfContractQuantity", form.ContractQuantity?.ToString("G29"));
                FormInputField(row.RelativeItem(), "PdfContractPrice", c => SealOptions(c, 2, true,
                    ("PdfContractPriceMonthly", form.ContractPriceType == "Monthly"), ("PdfContractPriceTotal", form.ContractPriceType == "Total")));
            });
            FormLine(column).Row(row =>
            {
                row.Spacing(10);
                FormInput(row.RelativeItem(), "PdfCurrency", string.IsNullOrWhiteSpace(form.CurrencyName) ? form.Currency : form.CurrencyName);
                FormInput(row.RelativeItem(), "PdfAmountExclTax", Amount(form.AmountExclTax));
                FormInput(row.RelativeItem(), "PdfAmountInclTax", Amount(form.AmountInclTax));
            });
            FormLine(column).Row(row =>
            {
                row.Spacing(10);
                FormInput(row.RelativeItem(), "PdfGuarantee", form.Guarantee);
                FormInputField(row.RelativeItem(), "PdfAcceptanceDefined", c => SealYesNo(c, form.AcceptanceDefined), 124);
            });
        }

        private void ComposeSealLegal(ColumnDescriptor column, SealApplicationDto form)
        {
            FormInputField(FormLine(column), "PdfLegalConfirm", c => c.Column(questions =>
            {
                questions.Spacing(7);
                void Question(string key, bool? answer)
                {
                    questions.Item().Text(Msg(key));
                    SealYesNo(questions.Item(), answer);
                }
                Question("PdfLegalDocsComplete", form.LegalDocsComplete);
                Question("PdfLegalAmountConsistent", form.LegalAmountConsistent);
                Question("PdfLegalIsStandardContract", form.LegalIsStandardContract);
            }));
            FormLine(column).PaddingLeft(FormInputLabelWidth).Border(0.5f).BorderColor(BorderColor)
                .CornerRadius(3).Background("#FAFAFA").Padding(9).Column(note =>
                {
                    note.Spacing(3);
                    note.Item().Text(Msg("PdfSealLegalNoteTitle")).SemiBold();
                    for (var i = 1; i <= 6; i++)
                        note.Item().Text(Msg($"PdfSealLegalNote{i}")).FontSize(8).FontColor(LabelTextColor);
                });
        }

        private void FormGridRow(ColumnDescriptor column, Func<string, bool> show,
            params (string Field, string Label, string? Value)[] fields)
        {
            var visible = fields.Where(field => show(field.Field)).ToArray();
            if (visible.Length == 0) return;

            FormLine(column).Row(row =>
            {
                row.Spacing(10);
                foreach (var field in visible)
                    FormInput(row.RelativeItem(), field.Label, field.Value);
                for (var i = visible.Length; i < 3; i++)
                    row.RelativeItem();
            });
        }

        private const float FormInputLabelWidth = 62;

        private static IContainer FormLine(ColumnDescriptor column) => column.Item().PreventPageBreak().PaddingBottom(9);

        private void SealDivider(ColumnDescriptor column, string key)
        {
            column.Item().EnsureSpace(65).PaddingTop(6).PaddingBottom(14).Row(row =>
            {
                row.RelativeItem().AlignMiddle().LineHorizontal(0.6f).LineColor(BorderColor);
                row.AutoItem().PaddingHorizontal(10).Text(Msg(key)).SemiBold().FontColor(LabelTextColor);
                row.RelativeItem().AlignMiddle().LineHorizontal(0.6f).LineColor(BorderColor);
            });
        }

        private void FormInputField(IContainer container, string key, Action<IContainer> content, float labelWidth = FormInputLabelWidth)
        {
            container.Row(row =>
            {
                row.ConstantItem(labelWidth).PaddingRight(4).AlignMiddle().Text(Msg(key)).FontColor(LabelTextColor);
                content(row.RelativeItem().AlignMiddle());
            });
        }

        private void FormInput(IContainer container, string key, string? value, float height = 19)
        {
            FormInputField(container, key, c => FormInputBox(c, height).Text(value ?? ""));
        }

        private static IContainer FormInputBox(IContainer container, float height) =>
            container.MinHeight(height).Border(0.5f).BorderColor(BorderColor)
                .CornerRadius(2).Background(LabelBgColor).PaddingHorizontal(6).PaddingVertical(4);

        private void SealChoices(ColumnDescriptor column, string key, int count, params (string Key, bool Selected)[] options)
        {
            FormInputField(FormLine(column), key, c => SealOptions(c, count, false, options));
        }

        private void SealYesNo(IContainer container, bool? value)
        {
            SealOptions(container.Width(90), 2, true, ("PdfYes", value == true), ("PdfNo", value == false));
        }

        private void SealOptions(IContainer container, int count, bool radio, params (string Key, bool Selected)[] options)
        {
            container.Column(lines =>
            {
                lines.Spacing(6);
                foreach (var group in options.Chunk(count))
                {
                    lines.Item().Row(row =>
                    {
                        row.Spacing(5);
                        foreach (var option in group)
                        {
                            row.RelativeItem().Row(item =>
                            {
                                item.ConstantItem(9).PaddingTop(2).Height(9).Svg(SealMark(radio, option.Selected));
                                item.RelativeItem().PaddingLeft(4).Text(Msg(option.Key)).FontSize(8.5f);
                            });
                        }
                        for (var i = group.Length; i < count; i++) row.RelativeItem();
                    });
                }
            });
        }

        private static string SealMark(bool radio, bool selected)
        {
            var outline = radio ? "<circle cx='7' cy='7' r='6'/>" : "<rect x='1' y='1' width='12' height='12' rx='1'/>";
            var mark = radio
                ? "<circle cx='7' cy='7' r='3.4' fill='#303133'/>"
                : "<path d='M3 7 L6 10 L11 4' fill='none' stroke='#303133' stroke-width='2'/>";
            return $"<svg xmlns='http://www.w3.org/2000/svg' width='14' height='14' viewBox='0 0 14 14'><g stroke='#909399' fill='#F5F7FA'>{outline}</g>{(selected ? mark : "")}</svg>";
        }

        private static string FormatAttachmentSize(int size) => size < 1024 ? $"{size} KB" : $"{size / 1024d:F2} MB";

        private void ComposeFormAttachments(ColumnDescriptor column, string key, IEnumerable<(string Name, string Size)> files)
        {
            FormInputField(column.Item().EnsureSpace(50).PaddingVertical(8), key, c => c.Table(table =>
            {
                table.ColumnsDefinition(widths =>
                {
                    widths.ConstantColumn(32);
                    widths.RelativeColumn();
                    widths.ConstantColumn(76);
                });
                table.Header(header =>
                {
                    header.Cell().Element(HeaderCell).AlignCenter().Text("#");
                    header.Cell().Element(HeaderCell).Text(Msg("PdfAttachmentName"));
                    header.Cell().Element(HeaderCell).AlignCenter().Text(Msg("PdfAttachmentSize"));
                });
                var index = 0;
                foreach (var (name, size) in files)
                {
                    table.Cell().Element(BodyCell).AlignCenter().Text((++index).ToString());
                    table.Cell().Element(BodyCell).Text(name);
                    table.Cell().Element(BodyCell).AlignCenter().Text(size);
                }
                if (index == 0)
                    table.Cell().ColumnSpan(3).Element(BodyCell).PaddingVertical(6).AlignCenter().Text(Msg("PdfNoData")).FontColor(MutedTextColor);
            }));
        }

        private void ComposeFixedReviewers(ColumnDescriptor column, List<FormAddReviewDto> reviewers)
        {
            column.Item().PreventPageBreak().PaddingVertical(12).Column(section =>
            {
                section.Item().PaddingBottom(12).LineHorizontal(0.6f).LineColor(BorderColor);
                FormInputField(section.Item(), "PdfSealAddReview", c => c.Table(table =>
                {
                    table.ColumnsDefinition(widths =>
                    {
                        widths.ConstantColumn(42);
                        widths.RelativeColumn(4);
                        widths.RelativeColumn(1.5f);
                        widths.RelativeColumn(2);
                    });
                    table.Header(header =>
                    {
                        header.Cell().Element(HeaderCell).AlignCenter().Text(Msg("PdfAddReviewOrder")).FontColor(LabelTextColor);
                        header.Cell().Element(HeaderCell).Text(Msg("PdfAddReviewDept")).FontColor(LabelTextColor);
                        header.Cell().Element(HeaderCell).Text(Msg("PdfSealReviewUserNo")).FontColor(LabelTextColor);
                        header.Cell().Element(HeaderCell).Text(Msg("PdfSealReviewName")).FontColor(LabelTextColor);
                    });
                    foreach (var reviewer in BuildFixedAddReviewRows(reviewers))
                    {
                        table.Cell().Element(BodyCell).AlignCenter().Text(reviewer.SortOrder.ToString());
                        table.Cell().Element(BodyCell).Text(reviewer.DeptName);
                        table.Cell().Element(BodyCell).Text(reviewer.UserNo);
                        table.Cell().Element(BodyCell).Text(reviewer.UserName);
                    }
                }));
            });
        }

        private static List<FormAddReviewDto> BuildFixedAddReviewRows(List<FormAddReviewDto> reviewers)
        {
            var rows = Enumerable.Range(1, 5).Select(order => new FormAddReviewDto { SortOrder = order }).ToList();
            foreach (var reviewer in reviewers.Where(item => item.UserId != 0))
            {
                var row = reviewer.SortOrder >= 1 && reviewer.SortOrder <= rows.Count
                    ? rows[reviewer.SortOrder - 1]
                    : rows.FirstOrDefault(item => item.UserId == 0);
                if (row == null) continue;
                row.UserId = reviewer.UserId;
                row.UserNo = reviewer.UserNo;
                row.UserName = reviewer.UserName;
                row.DeptName = reviewer.DeptName;
            }
            return rows;
        }

        #endregion

        #region 系统账号申请单PDF

        private async Task<Result<FormPdfDto>> PrintSystemAccountRequestPdf(long formId, bool checkPermission)
        {
            if (checkPermission && !await _formChecker.CanView(formId, "View"))
            {
                return Result<FormPdfDto>.Failure(400, _localization.ReturnMsg($"{_forms}NotCanView"));
            }

            var form = await _systemAccountRequestRepo.GetSystemAccountRequest(formId);
            form.Attachment = await _formmanger.GetAttachmentList(formId);
            form.AddReview = await _formmanger.GetAddReviewList(formId);
            form.ReviewRecord = await _formmanger.GetReviewRecordList(formId);
            form.StepFieldPermission = checkPermission
                ? await _formmanger.GetStepFieldPermissionList(formId, _loginuser.UserId)
                : [];

            var names = await _systemAccountRequestRepo.GetSystemAccountRequestPrint(form);

            var pdf = new FormPdfDto
            {
                FileName = $"{Msg("PdfSystemAccountRequestTitle")}_{form.FormNo}.pdf",
                FileStream = BuildSystemAccountRequestPdf(form, names)
            };
            return Result<FormPdfDto>.Ok(pdf);
        }

        private MemoryStream BuildSystemAccountRequestPdf(SystemAccountRequestDto form, SystemAccountRequestPrintDto names)
        {
            var show = BuildFieldVisibility(form.StepFieldPermission);

            var genderName = form.RequesterGender switch
            {
                1 => Msg("PdfGenderMale"),
                2 => Msg("PdfGenderFemale"),
                _ => string.Empty
            };

            var document = Document.Create(container => container.Page(page =>
            {
                ConfigurePage(page);
                page.Content().Column(column =>
                {
                    ComposeTitle(column, Msg("PdfSystemAccountRequestTitle"));
                    FormGridRow(column, show, ("FormNo", "PdfGridFormNo", form.FormNo),
                        ("ApplyDate", "PdfApplicantDate", form.ApplicantDate.ToString("yyyy-MM-dd")));
                    FormGridRow(column, show, ("UserNo", "PdfUserNo", form.ApplicantUserNo),
                        ("UserName", "PdfUserName", form.ApplicantUserName),
                        ("Department", "PdfDepartment", form.ApplicantDeptName));

                    if (show("FormNo") || show("ApplyDate") || show("UserNo") || show("UserName") || show("Department"))
                        column.Item().EnsureSpace(42).PaddingVertical(7).LineHorizontal(0.6f).LineColor(BorderColor);

                    if (show("RequesterUserDept"))
                    {
                        FormLine(column).Row(row =>
                        {
                            row.Spacing(5);
                            FormInput(row.RelativeItem(2), "PdfRequesterDept", names.DeptName);
                            row.RelativeItem();
                        });
                    }
                    FormGridRow(column, show, ("RequesterUserNo", "PdfRequesterUserNo", form.RequesterUserNo),
                        ("RequesterUserNameCn", "PdfRequesterNameCn", form.RequesterUserNameCn),
                        ("RequesterUserNameEn", "PdfRequesterNameEn", form.RequesterUserNameEn));
                    FormGridRow(column, show, ("Nationality", "PdfNationality", names.NationalityName),
                        ("RequesterGender", "PdfGender", genderName),
                        ("RequesterEmail", "PdfEmail", form.RequesterEmail));
                    if (show("Reason"))
                        FormInput(column.Item().EnsureSpace(54).PaddingBottom(9), "PdfReason", form.Reason, 44);

                    ComposeSystemAccountCards(column, names.Systems, show);
                    if (show("Upload"))
                        ComposeFormAttachments(column, "PdfAttachment", form.Attachment.Select(a => (a.AttachmentName, FormatAttachmentSize(a.AttachmentSize))));
                    if (show("AddReview") && show("AddReivew"))
                        ComposeFixedReviewers(column, form.AddReview);

                    column.Item().EnsureSpace(100).Column(review =>
                    {
                        review.Item().PaddingVertical(7).LineHorizontal(0.6f).LineColor(BorderColor);
                        ComposeReviewRecordTable(review, form.ReviewRecord, resultWeight: 1.5f);
                    });
                });
            }));
            return GeneratePdfStream(document);
        }

        private void ComposeSystemAccountCards(ColumnDescriptor column, List<SystemAccountSystemPrintDto> systems, Func<string, bool> show)
        {
            if (!show("System") && !show("Sites") && !show("Permissions") && !show("Rating")) return;

            column.Item().EnsureSpace(150).Column(section =>
            {
                section.Item().PaddingVertical(7).LineHorizontal(0.6f).LineColor(BorderColor);
                section.Item().Row(row =>
                {
                    row.ConstantItem(FormInputLabelWidth).PaddingTop(8).Text(Msg("PdfSystems")).FontColor(LabelTextColor);
                    row.RelativeItem().Column(cards =>
                    {
                        cards.Spacing(10);
                        if (systems.Count == 0)
                            FormInputBox(cards.Item(), 19).AlignCenter().Text(Msg("PdfNoData")).FontColor(MutedTextColor);

                        for (var i = 0; i < systems.Count; i++)
                            ComposeSystemAccountCard(cards.Item().EnsureSpace(135), systems[i], i + 1, show);
                    });
                });
            });
        }

        private void ComposeSystemAccountCard(IContainer container, SystemAccountSystemPrintDto system, int number, Func<string, bool> show)
        {
            container.Column(item =>
            {
                item.Item().Border(0.5f).BorderColor(BorderColor).CornerRadius(4)
                    .Background("#F9FAFB").Padding(9).Column(card =>
                    {
                        card.Spacing(9);
                        card.Item().Text($"#{number}").SemiBold();
                        if (show("System") || show("Sites"))
                        {
                            card.Item().Row(fields =>
                            {
                                fields.Spacing(12);
                                if (show("System"))
                                    FormInputField(fields.RelativeItem(), "PdfSystem", c => c.Text(system.SystemName));
                                if (show("Sites"))
                                    FormInputField(fields.RelativeItem(), "PdfSites", c => c.Text(string.Join("、", system.SiteNames)));
                            });
                        }
                        if (show("Permissions"))
                            FormInputField(card.Item(), "PdfPermissions", c => c.Text(string.Join("、", system.PermissionNames)));
                    });

                if (show("Rating"))
                    FormInputField(item.Item().PaddingTop(4).PaddingLeft(3), "PdfRating",
                        c => c.Text(text => AppendRatingStars(text, system.Rating ?? 0, 13)));
            });
        }

        #endregion

        #region PDF通用组件（多表单共用：样式、页面、标题、栏位行、表格）

        private const string FontFamilyName = "Microsoft YaHei";
        private const string BorderColor = "#DCDFE6";
        private const string LabelBgColor = "#F5F7FA";
        private const string LabelTextColor = "#606266";
        private const string BodyTextColor = "#303133";
        private const string MutedTextColor = "#909399";
        private const string EmphasizedColor = "#F56C6C";
        private const string HighlightColor = "#409EFF";
        private const string RatingStarColor = "#F7BA2A";

        private string Msg(string key)
        {
            return _localization.ReturnMsg($"{_forms}{key}");
        }

        private static void ConfigurePage(PageDescriptor page)
        {
            page.Size(PageSizes.A4);
            page.Margin(28);
            page.DefaultTextStyle(style => style.FontSize(9).FontFamily(FontFamilyName).FontColor(BodyTextColor));
        }

        private static void ComposeTitle(ColumnDescriptor column, string title)
        {
            column.Item().AlignCenter().Text(title).FontSize(14).SemiBold();
            column.Item().PaddingTop(10).LineHorizontal(0.75f).LineColor(BorderColor);
            column.Item().PaddingTop(14);
        }

        // 未配置的栏位默认显示
        private static Func<string, bool> BuildFieldVisibility(List<StepFieldPermissionDto> permissions)
        {
            var fieldVisible = permissions
                .GroupBy(permission => permission.FieldKey)
                .ToDictionary(group => group.Key, group => group.Any(permission => permission.IsVisible == 1));

            return fieldKey => !fieldVisible.TryGetValue(fieldKey, out var isVisible) || isVisible;
        }

        private void ComposeReviewRecordTable(ColumnDescriptor column, List<FormReviewRecordDto> reviewRecords, float resultWeight = 1.2f)
        {
            column.Item().PaddingTop(6).Text(Msg("PdfReviewRecord")).FontSize(11).SemiBold();

            column.Item().PaddingTop(8).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(30);
                    columns.RelativeColumn(2f);
                    columns.RelativeColumn(2f);
                    columns.RelativeColumn(resultWeight);
                    columns.RelativeColumn(5.2f - resultWeight);
                    columns.RelativeColumn(2.4f);
                });

                table.Header(header =>
                {
                    header.Cell().Element(HeaderCell).Text("#").FontColor(LabelTextColor);
                    header.Cell().Element(HeaderCell).Text(Msg("PdfReviewStep")).FontColor(LabelTextColor);
                    header.Cell().Element(HeaderCell).Text(Msg("PdfReviewUser")).FontColor(LabelTextColor);
                    header.Cell().Element(HeaderCell).Text(Msg("PdfReviewResult")).FontColor(LabelTextColor);
                    header.Cell().Element(HeaderCell).Text(Msg("PdfComment")).FontColor(LabelTextColor);
                    header.Cell().Element(HeaderCell).AlignCenter().Text(Msg("PdfReviewTime")).FontColor(LabelTextColor);
                });

                if (reviewRecords.Count == 0)
                {
                    table.Cell().ColumnSpan(6).Element(BodyCell).AlignCenter().Text(Msg("PdfNoData")).FontColor(MutedTextColor);
                    return;
                }

                var index = 1;
                foreach (var record in reviewRecords)
                {
                    table.Cell().Element(BodyCell).Text(index++.ToString());
                    table.Cell().Element(BodyCell).Text(record.StepName);

                    // 审批人：非本人审批（兼、代、自动指派）时在姓名右侧标注审批身份
                    table.Cell().Element(BodyCell).Row(user =>
                    {
                        user.RelativeItem().Text(record.OperationUserName);
                        if (record.AppointmentType != AppointmentType.Actual.ToEnumString() && !string.IsNullOrWhiteSpace(record.AppointmentTypeName))
                        {
                            user.AutoItem().PaddingLeft(4).Text(record.AppointmentTypeName).FontSize(7f).FontColor(MutedTextColor);
                        }
                    });

                    // 审批结果：驳回时在结果下方补充驳回至的步骤
                    table.Cell().Element(BodyCell).Column(result =>
                    {
                        result.Item().Text(record.ReviewResultName);
                        if (record.ReviewResult == ReviewResult.Reject.ToEnumString() && !string.IsNullOrWhiteSpace(record.RejectStepName))
                        {
                            result.Item().Text($"({record.RejectStepName})").FontSize(7.5f).FontColor(MutedTextColor);
                        }
                    });
                    table.Cell().Element(BodyCell).Text(record.Comment ?? string.Empty);
                    table.Cell().Element(BodyCell).Text(record.ReviewDateTime.ToString("yyyy-MM-dd HH:mm:ss"));
                }
            });
        }

        private static MemoryStream GeneratePdfStream(Document document)
        {
            var stream = new MemoryStream();
            document.GeneratePdf(stream);
            stream.Position = 0;    // 必须归零，否则 File() 读到 0 字节
            return stream;
        }

        #region 单元格样式

        private static IContainer HeaderCell(IContainer container)
        {
            return container.Border(0.5f)
                            .BorderColor(BorderColor)
                            .Background(LabelBgColor)
                            .PaddingVertical(5)
                            .PaddingHorizontal(6)
                            .AlignMiddle();
        }

        private static IContainer BodyCell(IContainer container)
        {
            return container.Border(0.5f)
                            .BorderColor(BorderColor)
                            .PaddingVertical(5)
                            .PaddingHorizontal(6)
                            .AlignMiddle();
        }

        #endregion

        #endregion
    }
}
