using Microsoft.Extensions.Logging;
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
        private readonly ILogger<FormPrintService> _logger;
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
        /// 从系统字体目录按文件注册微软雅黑，避免 UseSystemFonts 在中文系统上解析出本地化家族名"微软雅黑"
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

        public FormPrintService(CurrentUser loginuser, ILogger<FormPrintService> logger, Language lang, FormPermissionChecker formChecker, LeaveRequestRepository leaveRequestRepo, LeaveCancellRepository leaveCancellRepo, DocumentCirculateRepository documentCirculateRepo, OverseasTripAppRepository overseasTripAppRepo, InformationRequestRepository informationRequestRepo, SystemAccountRequestRepository systemAccountRequestRepo, SealApplicationRepository sealApplicationRepo, FormManager formmanger, LocalizationService localization, MinioService minioService)
        {
            _loginuser = loginuser;
            _logger = logger;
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
        /// 按前缀分发打印：LVR请假单/LCF销假单/DCS传签单/TRV出差单/INF资讯需求单/SAA系统账号申请单；checkPermission=false 跳过权限校验（综合查询打印用）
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

            var leavePeriod = form.StartDateTime.HasValue && form.EndDateTime.HasValue
                ? $"{form.StartDateTime:yyyy-MM-dd  HH:mm}  ~  {form.EndDateTime:yyyy-MM-dd  HH:mm}"
                : string.Empty;

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    ConfigurePage(page);

                    page.Content().Column(column =>
                    {
                        ComposeTitle(column, Msg("PdfLeaveRequestTitle"));

                        var row1 = new List<PdfField>();
                        if (show("FormNo")) row1.Add(new PdfField(Msg("PdfFormNo"), form.FormNo, Width: FirstValueCellWidth));
                        if (show("ApplyDate")) row1.Add(new PdfField(Msg("PdfApplicantDate"), form.ApplicantDate.ToString("yyyy-MM-dd")));
                        ComposeFieldRow(column, row1);

                        var row2 = new List<PdfField>();
                        if (show("UserNo")) row2.Add(new PdfField(Msg("PdfUserNo"), form.ApplicantUserNo, Weight: 0.7f));
                        if (show("UserName")) row2.Add(new PdfField(Msg("PdfUserName"), form.ApplicantUserName, Weight: 0.7f));
                        if (show("Department")) row2.Add(new PdfField(Msg("PdfDepartment"), form.ApplicantDeptName, Weight: 1.6f));
                        ComposeFieldRow(column, row2);

                        var row3 = new List<PdfField>();
                        if (show("LeaveType")) row3.Add(new PdfField(Msg("PdfLeaveType"), leaveTypeName ?? string.Empty, Width: FirstValueCellWidth));
                        if (show("SelectAgent")) row3.Add(new PdfField(Msg("PdfAgentUser"), form.AgentUserName ?? string.Empty));
                        ComposeFieldRow(column, row3);

                        var row4 = new List<PdfField>();
                        if (show("LeavePeriod")) row4.Add(new PdfField(Msg("PdfLeavePeriod"), leavePeriod, Weight: 3f));
                        if (show("LeaveHours")) row4.Add(new PdfField(Msg("PdfLeaveHours"), (form.LeaveHours ?? 0).ToString("0.00"), Emphasized: true));
                        ComposeFieldRow(column, row4);

                        if (show("LeaveReason"))
                        {
                            ComposeFieldRow(column, new List<PdfField>
                            {
                                new PdfField(Msg("PdfLeaveReason"), form.LeaveReason ?? string.Empty, MinHeight: 44f)
                            });
                        }

                        if (show("Upload"))
                        {
                            ComposeAttachmentTable(column, form.Attachment);
                        }

                        ComposeReviewRecordTable(column, form.ReviewRecord);
                    });
                });
            });

            return GeneratePdfStream(document);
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

            var cancellPeriod = form.StartDateTime.HasValue && form.EndDateTime.HasValue
                ? $"{form.StartDateTime:yyyy-MM-dd  HH:mm}  ~  {form.EndDateTime:yyyy-MM-dd  HH:mm}"
                : string.Empty;

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    ConfigurePage(page);

                    page.Content().Column(column =>
                    {
                        ComposeTitle(column, Msg("PdfLeaveCancellTitle"));

                        var row1 = new List<PdfField>();
                        if (show("FormNo")) row1.Add(new PdfField(Msg("PdfFormNo"), form.FormNo, Width: FirstValueCellWidth));
                        if (show("ApplyDate")) row1.Add(new PdfField(Msg("PdfApplicantDate"), form.ApplicantDate.ToString("yyyy-MM-dd")));
                        ComposeFieldRow(column, row1);

                        var row2 = new List<PdfField>();
                        if (show("UserNo")) row2.Add(new PdfField(Msg("PdfUserNo"), form.ApplicantUserNo, Weight: 0.7f));
                        if (show("UserName")) row2.Add(new PdfField(Msg("PdfUserName"), form.ApplicantUserName, Weight: 0.7f));
                        if (show("Department")) row2.Add(new PdfField(Msg("PdfDepartment"), form.ApplicantDeptName, Weight: 1.6f));
                        ComposeFieldRow(column, row2);

                        if (show("LeaveRequestTable"))
                        {
                            ComposeLeaveRequestTable(column, leaveRequest);
                        }

                        var row3 = new List<PdfField>();
                        if (show("TimePeriod")) row3.Add(new PdfField(Msg("PdfCancellPeriod"), cancellPeriod, Weight: 3f));
                        if (show("Hour")) row3.Add(new PdfField(Msg("PdfCancellHours"), (form.CancellHours ?? 0).ToString("0.00"), Emphasized: true, ValueColor: HighlightColor));
                        ComposeFieldRow(column, row3);

                        ComposeReviewRecordTable(column, form.ReviewRecord);
                    });
                });
            });

            return GeneratePdfStream(document);
        }

        private void ComposeLeaveRequestTable(ColumnDescriptor column, LeaveRequestDetailDto? leaveRequest)
        {
            column.Item().PaddingBottom(10).Row(row =>
            {
                row.ConstantItem(LabelCellWidth).Element(LabelCell).Text(Msg("PdfOriginalLeaveRequest")).FontColor(LabelTextColor);
                row.RelativeItem().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(2f);
                        columns.RelativeColumn(1.6f);
                        columns.RelativeColumn(4f);
                        columns.RelativeColumn(1.4f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(HeaderCell).AlignCenter().Text(Msg("PdfLeaveRequestNo")).FontColor(LabelTextColor);
                        header.Cell().Element(HeaderCell).AlignCenter().Text(Msg("PdfLeaveType")).FontColor(LabelTextColor);
                        header.Cell().Element(HeaderCell).AlignCenter().Text(Msg("PdfLeavePeriod")).FontColor(LabelTextColor);
                        header.Cell().Element(HeaderCell).AlignCenter().Text(Msg("PdfLeaveRequestHours")).FontColor(LabelTextColor);
                    });

                    if (leaveRequest == null)
                    {
                        table.Cell().ColumnSpan(4).Element(BodyCell).AlignCenter().Text(Msg("PdfNoData")).FontColor(MutedTextColor);
                        return;
                    }

                    var leavePeriod = leaveRequest.StartDateTime.HasValue && leaveRequest.EndDateTime.HasValue
                        ? $"{leaveRequest.StartDateTime:yyyy-MM-dd  HH:mm}  ~  {leaveRequest.EndDateTime:yyyy-MM-dd  HH:mm}"
                        : string.Empty;

                    table.Cell().Element(BodyCell).AlignCenter().Text(leaveRequest.LeaveRequestNo);
                    table.Cell().Element(BodyCell).AlignCenter().Text(leaveRequest.LeaveTypeName ?? string.Empty);
                    table.Cell().Element(BodyCell).AlignCenter().Text(leavePeriod);
                    table.Cell().Element(BodyCell).AlignCenter().Text((leaveRequest.LeaveHours ?? 0).ToString("0.00")).FontColor(EmphasizedColor).SemiBold();
                });
            });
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

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    ConfigurePage(page);

                    page.Content().Column(column =>
                    {
                        ComposeTitle(column, Msg("PdfDocumentCirculateTitle"));

                        var row1 = new List<PdfField>();
                        if (show("FormNo")) row1.Add(new PdfField(Msg("PdfFormNo"), form.FormNo, Width: FirstValueCellWidth));
                        if (show("ApplyDate")) row1.Add(new PdfField(Msg("PdfApplicantDate"), form.ApplicantDate.ToString("yyyy-MM-dd")));
                        ComposeFieldRow(column, row1);

                        var row2 = new List<PdfField>();
                        if (show("UserNo")) row2.Add(new PdfField(Msg("PdfUserNo"), form.ApplicantUserNo, Weight: 0.7f));
                        if (show("UserName")) row2.Add(new PdfField(Msg("PdfUserName"), form.ApplicantUserName, Weight: 0.7f));
                        if (show("Department")) row2.Add(new PdfField(Msg("PdfDepartment"), form.ApplicantDeptName, Weight: 1.6f));
                        ComposeFieldRow(column, row2);

                        if (show("IssueDept"))
                        {
                            ComposeFieldRow(column, new List<PdfField>
                            {
                                new PdfField(Msg("PdfIssueDept"), form.IssueDept ?? string.Empty)
                            });
                        }

                        if (show("CirculationPurpose"))
                        {
                            ComposeFieldRow(column, new List<PdfField>
                            {
                                new PdfField(Msg("PdfCirculationPurpose"), form.CirculationPurpose ?? string.Empty, MinHeight: 44f)
                            });
                        }

                        // 内容摘要为富文本编辑器产生的HTML
                        if (show("ContentSummary"))
                        {
                            ComposeHtmlFieldRow(column, Msg("PdfContentSummary"), form.ContentSummary, 66f);
                        }

                        if (show("Upload"))
                        {
                            ComposeAttachmentTable(column, form.Attachment);
                        }

                        // AddReivew 为表单栏位配置中的原始拼写
                        if (show("AddReivew"))
                        {
                            ComposeAddReviewTable(column, form.AddReview);
                        }

                        ComposeReviewRecordTable(column, form.ReviewRecord);
                    });
                });
            });

            return GeneratePdfStream(document);
        }

        private void ComposeAddReviewTable(ColumnDescriptor column, List<FormAddReviewDto> addReviews)
        {
            column.Item().PaddingBottom(10).Row(row =>
            {
                row.ConstantItem(LabelCellWidth).Element(LabelCell).Text(Msg("PdfAddReview")).FontColor(LabelTextColor);
                row.RelativeItem().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(40);
                        columns.RelativeColumn(4f);
                        columns.RelativeColumn(2f);
                        columns.RelativeColumn(2.4f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(HeaderCell).AlignCenter().Text(Msg("PdfAddReviewOrder")).FontColor(LabelTextColor);
                        header.Cell().Element(HeaderCell).Text(Msg("PdfAddReviewDept")).FontColor(LabelTextColor);
                        header.Cell().Element(HeaderCell).Text(Msg("PdfUserNo")).FontColor(LabelTextColor);
                        header.Cell().Element(HeaderCell).Text(Msg("PdfUserName")).FontColor(LabelTextColor);
                    });

                    if (addReviews.Count == 0)
                    {
                        table.Cell().ColumnSpan(4).Element(BodyCell).AlignCenter().Text(Msg("PdfNoData")).FontColor(MutedTextColor);
                        return;
                    }

                    foreach (var addReview in addReviews)
                    {
                        table.Cell().Element(BodyCell).AlignCenter().Text(addReview.SortOrder.ToString());
                        table.Cell().Element(BodyCell).Text(addReview.DeptName);
                        table.Cell().Element(BodyCell).Text(addReview.UserNo);
                        table.Cell().Element(BodyCell).Text(addReview.UserName);
                    }
                });
            });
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

            var tripPeriod = form.StartDate.HasValue && form.EndDate.HasValue
                ? $"{form.StartDate:yyyy-MM-dd}  ~  {form.EndDate:yyyy-MM-dd}"
                : string.Empty;

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    ConfigurePage(page);

                    page.Content().Column(column =>
                    {
                        ComposeTitle(column, Msg("PdfOverseasTripTitle"));

                        var row1 = new List<PdfField>();
                        if (show("FormNo")) row1.Add(new PdfField(Msg("PdfFormNo"), form.FormNo, Width: FirstValueCellWidth));
                        if (show("ApplyDate")) row1.Add(new PdfField(Msg("PdfApplicantDate"), form.ApplicantDate.ToString("yyyy-MM-dd")));
                        ComposeFieldRow(column, row1);

                        var row2 = new List<PdfField>();
                        if (show("UserNo")) row2.Add(new PdfField(Msg("PdfUserNo"), form.ApplicantUserNo, Weight: 0.7f));
                        if (show("UserName")) row2.Add(new PdfField(Msg("PdfUserName"), form.ApplicantUserName, Weight: 0.7f));
                        if (show("Department")) row2.Add(new PdfField(Msg("PdfDepartment"), form.ApplicantDeptName, Weight: 1.6f));
                        ComposeFieldRow(column, row2);

                        var row3 = new List<PdfField>();
                        if (show("DepartureSite")) row3.Add(new PdfField(Msg("PdfDepartureSite"), form.DepartureSiteName ?? string.Empty));
                        if (show("DestinationSite")) row3.Add(new PdfField(Msg("PdfDestinationSite"), form.DestinationSiteName ?? string.Empty));
                        ComposeFieldRow(column, row3);

                        if (show("TripReason"))
                        {
                            ComposeFieldRow(column, new List<PdfField>
                            {
                                new PdfField(Msg("PdfTripReason"), form.TripReason ?? string.Empty, MinHeight: 44f)
                            });
                        }

                        var row4 = new List<PdfField>();
                        if (show("OutboundTravel")) row4.Add(new PdfField(Msg("PdfOutboundTravel"), form.OutboundTravelName ?? string.Empty));
                        if (show("ReturnTravel")) row4.Add(new PdfField(Msg("PdfReturnTravel"), form.ReturnTravelName ?? string.Empty));
                        ComposeFieldRow(column, row4);

                        var row5 = new List<PdfField>();
                        if (show("TripPeriod")) row5.Add(new PdfField(Msg("PdfTripPeriod"), tripPeriod, Weight: 3f));
                        if (show("TripDays")) row5.Add(new PdfField(Msg("PdfTripDays"), (form.Days ?? 0).ToString("0.##"), Emphasized: true));
                        ComposeFieldRow(column, row5);

                        if (show("JobDescription"))
                        {
                            ComposeFieldRow(column, new List<PdfField>
                            {
                                new PdfField(Msg("PdfJobDescription"), form.JobDescription ?? string.Empty, MinHeight: 70f)
                            });
                        }

                        if (show("Upload"))
                        {
                            ComposeAttachmentTable(column, form.Attachment);
                        }

                        if (show("AddReivew"))
                        {
                            ComposeAddReviewTable(column, form.AddReview);
                        }

                        ComposeReviewRecordTable(column, form.ReviewRecord);
                    });
                });
            });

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

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    ConfigurePage(page);

                    page.Content().Column(column =>
                    {
                        ComposeTitle(column, Msg("PdfInformationRequestTitle"));

                        var row1 = new List<PdfField>();
                        if (show("FormNo")) row1.Add(new PdfField(Msg("PdfFormNo"), form.FormNo, Width: FirstValueCellWidth));
                        if (show("ApplyDate")) row1.Add(new PdfField(Msg("PdfApplicantDate"), form.ApplicantDate.ToString("yyyy-MM-dd")));
                        ComposeFieldRow(column, row1);

                        var row2 = new List<PdfField>();
                        if (show("UserNo")) row2.Add(new PdfField(Msg("PdfUserNo"), form.ApplicantUserNo, Weight: 0.7f));
                        if (show("UserName")) row2.Add(new PdfField(Msg("PdfUserName"), form.ApplicantUserName, Weight: 0.7f));
                        if (show("Department")) row2.Add(new PdfField(Msg("PdfDepartment"), form.ApplicantDeptName, Weight: 1.6f));
                        ComposeFieldRow(column, row2);

                        var row3 = new List<PdfField>();
                        if (show("Category")) row3.Add(new PdfField(Msg("PdfCategory"), form.CategoryName ?? string.Empty, Width: FirstValueCellWidth));
                        if (show("EstimatedDays")) row3.Add(new PdfField(Msg("PdfEstimatedDays"), form.EstimatedDays?.ToString("0.##") ?? string.Empty));
                        ComposeFieldRow(column, row3);

                        if (show("CurrentSituation"))
                        {
                            ComposeFieldRow(column, new List<PdfField>
                            {
                                new PdfField(Msg("PdfCurrentSituation"), form.CurrentSituation ?? string.Empty, MinHeight: 60f)
                            });
                        }

                        if (show("Expectations"))
                        {
                            ComposeFieldRow(column, new List<PdfField>
                            {
                                new PdfField(Msg("PdfExpectations"), form.Expectations ?? string.Empty, MinHeight: 60f)
                            });
                        }

                        if (show("Upload"))
                        {
                            ComposeAttachmentTable(column, form.Attachment);
                        }

                        if (show("AddReivew"))
                        {
                            ComposeAddReviewTable(column, form.AddReview);
                        }

                        if (show("Rating") && form.Rating.HasValue)
                        {
                            ComposeRatingRow(column, form.Rating.Value);
                        }

                        ComposeReviewRecordTable(column, form.ReviewRecord);
                    });
                });
            });

            return GeneratePdfStream(document);
        }

        // 评分：星标 + 中英文文案，星标数与 Rating(1~5) 对应
        private void ComposeRatingRow(ColumnDescriptor column, int rating)
        {
            column.Item().PaddingBottom(10).Row(row =>
            {
                row.ConstantItem(LabelCellWidth).Element(LabelCell).Text(Msg("PdfRating")).FontColor(LabelTextColor);
                row.RelativeItem().Element(container => ValueCell(container)).Text(text =>
                {
                    AppendRatingStars(text, rating, 12);
                    text.Span($"   {RatingLabel(rating)}").FontColor(BodyTextColor);
                });
            });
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
            // 未配置流程（无当前步骤）时不按步骤栏位权限过滤
            var show = form.CurrentStepId == null
                ? new Func<string, bool>(_ => true)
                : BuildFieldVisibility(form.StepFieldPermission);

            var isContract = form.IsContract == true;
            var isNonContract = form.IsContract == false;
            var showSupplierFields = isContract && (form.ContractTypeFixedAsset || form.ContractTypeContracting);

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    ConfigurePage(page);

                    page.Content().Column(column =>
                    {
                        ComposeTitle(column, Msg("PdfSealApplicationTitle"));

                        var row1 = new List<PdfField>();
                        if (show("FormNo")) row1.Add(new PdfField(Msg("PdfFormNo"), form.FormNo, Width: FirstValueCellWidth));
                        if (show("ApplyDate")) row1.Add(new PdfField(Msg("PdfApplicantDate"), form.ApplicantDate.ToString("yyyy-MM-dd")));
                        ComposeFieldRow(column, row1);

                        var row2 = new List<PdfField>();
                        if (show("UserNo")) row2.Add(new PdfField(Msg("PdfUserNo"), form.ApplicantUserNo, Weight: 0.7f));
                        if (show("UserName")) row2.Add(new PdfField(Msg("PdfUserName"), form.ApplicantUserName, Weight: 0.7f));
                        if (show("Department")) row2.Add(new PdfField(Msg("PdfDepartment"), form.ApplicantDeptName, Weight: 1.6f));
                        ComposeFieldRow(column, row2);

                        if (show("SealCompany"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfSealCompany"), form.SealCompanyName ?? string.Empty) });
                        }

                        if (show("SealDocName"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfSealDocName"), form.SealDocName ?? string.Empty, MinHeight: 30f) });
                        }

                        if (show("SealCategory"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfSealCategory"), BuildSealCategoryText(form)) });
                        }

                        if (form.SealOther && show("SealCategory"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfSealOtherDesc"), form.SealOtherDesc ?? string.Empty) });
                        }

                        if (show("Counterparty"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfCounterparty"), form.Counterparty ?? string.Empty, MinHeight: 26f) });
                        }

                        if (showSupplierFields && show("SupplierCode"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfSupplierCode"), form.SupplierCode ?? string.Empty) });
                        }

                        if (show("SealReason"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfSealReason"), form.SealReason ?? string.Empty, MinHeight: 26f) });
                        }

                        if (show("IsContract"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfIsContract"), YesNo(form.IsContract)) });
                        }

                        if (isContract && show("LegalNo"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfLegalNo"), form.LegalNo ?? string.Empty) });
                        }

                        if (isContract && show("ContractType"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfContractType"), BuildContractTypeText(form)) });
                        }

                        if (isNonContract && show("NonContractType"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfNonContractType"), BuildNonContractTypeText(form)) });
                        }

                        if (showSupplierFields && show("PurchaseOrderNo"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfPurchaseOrderNo"), form.PurchaseOrderNo ?? string.Empty) });
                        }

                        if (show("VoidOrderNo"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfVoidOrderNo"), form.VoidOrderNo ?? string.Empty) });
                        }

                        if (isContract && show("SealLocation"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfSealLocation"), BuildSealLocationText(form)) });
                        }

                        if (isContract && show("ContractContent"))
                        {
                            ComposeFieldRow(column, new List<PdfField>
                            {
                                new PdfField(Msg("PdfContractYears"), string.IsNullOrWhiteSpace(form.ContractYears) ? string.Empty : form.ContractYears),
                                new PdfField(Msg("PdfContractPeriod"), $"{form.ContractStartDate?.ToString("yyyy-MM-dd")} ~ {form.ContractEndDate?.ToString("yyyy-MM-dd")}")
                            });

                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfContractSubject"), form.ContractSubject ?? string.Empty, MinHeight: 26f) });

                            ComposeFieldRow(column, new List<PdfField>
                            {
                                new PdfField(Msg("PdfContractQuantity"), form.ContractQuantity?.ToString("0.##") ?? string.Empty),
                                new PdfField(Msg("PdfContractPrice"), form.ContractPriceType == "Monthly" ? Msg("PdfContractPriceMonthly") : (form.ContractPriceType == "Total" ? Msg("PdfContractPriceTotal") : string.Empty))
                            });

                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfCurrency"), form.CurrencyName ?? string.Empty) });

                            ComposeFieldRow(column, new List<PdfField>
                            {
                                new PdfField(Msg("PdfAmountExclTax"), form.AmountExclTax?.ToString("#,##0.##") ?? string.Empty),
                                new PdfField(Msg("PdfAmountInclTax"), form.AmountInclTax?.ToString("#,##0.##") ?? string.Empty)
                            });

                            ComposeFieldRow(column, new List<PdfField>
                            {
                                new PdfField(Msg("PdfGuarantee"), form.Guarantee ?? string.Empty),
                                new PdfField(Msg("PdfAcceptanceDefined"), YesNo(form.AcceptanceDefined))
                            });
                        }

                        if (show("RequiredDocs"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfRequiredDocs"), BuildRequiredDocsText(form)) });
                        }

                        if (show("LegalConfirm"))
                        {
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfLegalDocsComplete"), YesNo(form.LegalDocsComplete)) });
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfLegalAmountConsistent"), YesNo(form.LegalAmountConsistent)) });
                            ComposeFieldRow(column, new List<PdfField> { new PdfField(Msg("PdfLegalIsStandardContract"), YesNo(form.LegalIsStandardContract)) });
                        }

                        if (show("Upload"))
                        {
                            ComposeAttachmentTable(column, form.Attachment);
                        }

                        if (show("AddReview"))
                        {
                            ComposeAddReviewTable(column, form.AddReview);
                        }

                        ComposeReviewRecordTable(column, form.ReviewRecord);
                    });
                });
            });

            return GeneratePdfStream(document);
        }

        private string YesNo(bool? value) => value == true ? Msg("PdfYes") : (value == false ? Msg("PdfNo") : string.Empty);

        private string BuildSealCategoryText(SealApplicationDto form)
        {
            var items = new List<string>();
            if (form.SealOfficial) items.Add(Msg("PdfSealOfficial"));
            if (form.SealStamp) items.Add(Msg("PdfSealStamp"));
            if (form.SealSigningBar) items.Add(Msg("PdfSealSigningBar"));
            if (form.SealContract) items.Add(Msg("PdfSealContractSeal"));
            if (form.SealOther) items.Add(Msg("PdfSealOther"));
            return string.Join("、", items);
        }

        private string BuildContractTypeText(SealApplicationDto form)
        {
            var items = new List<string>();
            if (form.ContractTypeConfidential) items.Add(Msg("PdfContractTypeConfidential"));
            if (form.ContractTypeSales) items.Add(Msg("PdfContractTypeSales"));
            if (form.ContractTypeLease) items.Add(Msg("PdfContractTypeLease"));
            if (form.ContractTypeMaintenance) items.Add(Msg("PdfContractTypeMaintenance"));
            if (form.ContractTypeFixedAsset) items.Add(Msg("PdfContractTypeFixedAsset"));
            if (form.ContractTypeContracting) items.Add(Msg("PdfContractTypeContracting"));
            if (form.ContractTypeLabor) items.Add(Msg("PdfContractTypeLabor"));
            if (form.ContractTypeSupplier) items.Add(Msg("PdfContractTypeSupplier"));
            if (form.ContractTypeOther) items.Add(Msg("PdfContractTypeOther"));
            return string.Join("、", items);
        }

        private string BuildNonContractTypeText(SealApplicationDto form)
        {
            var items = new List<string>();
            if (form.NonContractAcceptance) items.Add(Msg("PdfNonContractAcceptance"));
            if (form.NonContractCustoms) items.Add(Msg("PdfNonContractCustoms"));
            if (form.NonContractPacking) items.Add(Msg("PdfNonContractPacking"));
            if (form.NonContractInvoice) items.Add(Msg("PdfNonContractInvoice"));
            if (form.NonContractStatement) items.Add(Msg("PdfNonContractStatement"));
            if (form.NonContractOther) items.Add(Msg("PdfNonContractOther"));
            return string.Join("、", items);
        }

        private string BuildSealLocationText(SealApplicationDto form)
        {
            var items = new List<string>();
            if (form.SealLocationLocal) items.Add(Msg("PdfSealLocationLocal"));
            if (form.SealLocationTaipei) items.Add(Msg("PdfSealLocationTaipei"));
            return string.Join("、", items);
        }

        private string BuildRequiredDocsText(SealApplicationDto form)
        {
            var items = new List<string>();
            if (form.ReqDocContract) items.Add(Msg("PdfReqDocContract"));
            if (form.ReqDocSpec) items.Add(Msg("PdfReqDocSpec"));
            if (form.ReqDocQuotation) items.Add(Msg("PdfReqDocQuotation"));
            if (form.ReqDocAcceptance) items.Add(Msg("PdfReqDocAcceptance"));
            if (form.ReqDocOther) items.Add(Msg("PdfReqDocOther"));
            return string.Join("、", items);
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

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    ConfigurePage(page);

                    page.Content().Column(column =>
                    {
                        ComposeTitle(column, Msg("PdfSystemAccountRequestTitle"));

                        var row1 = new List<PdfField>();
                        if (show("FormNo")) row1.Add(new PdfField(Msg("PdfFormNo"), form.FormNo, Width: FirstValueCellWidth));
                        if (show("ApplyDate")) row1.Add(new PdfField(Msg("PdfApplicantDate"), form.ApplicantDate.ToString("yyyy-MM-dd")));
                        ComposeFieldRow(column, row1);

                        var row2 = new List<PdfField>();
                        if (show("UserNo")) row2.Add(new PdfField(Msg("PdfUserNo"), form.ApplicantUserNo, Weight: 0.7f));
                        if (show("UserName")) row2.Add(new PdfField(Msg("PdfUserName"), form.ApplicantUserName, Weight: 0.7f));
                        if (show("Department")) row2.Add(new PdfField(Msg("PdfDepartment"), form.ApplicantDeptName, Weight: 1.6f));
                        ComposeFieldRow(column, row2);

                        column.Item().PaddingBottom(12).LineHorizontal(0.5f).LineColor(BorderColor);

                        if (show("RequesterUserDept"))
                        {
                            ComposeFieldRow(column, new List<PdfField>
                            {
                                new PdfField(Msg("PdfRequesterDept"), names.DeptName)
                            });
                        }

                        var row3 = new List<PdfField>();
                        if (show("RequesterUserNo")) row3.Add(new PdfField(Msg("PdfRequesterUserNo"), form.RequesterUserNo ?? string.Empty, Width: FirstValueCellWidth));
                        if (show("RequesterUserNameCn")) row3.Add(new PdfField(Msg("PdfRequesterNameCn"), form.RequesterUserNameCn ?? string.Empty));
                        if (show("RequesterUserNameEn")) row3.Add(new PdfField(Msg("PdfRequesterNameEn"), form.RequesterUserNameEn ?? string.Empty));
                        ComposeFieldRow(column, row3);

                        var row4 = new List<PdfField>();
                        if (show("Nationality")) row4.Add(new PdfField(Msg("PdfNationality"), names.NationalityName, Width: FirstValueCellWidth));
                        if (show("RequesterGender")) row4.Add(new PdfField(Msg("PdfGender"), genderName));
                        if (show("RequesterEmail")) row4.Add(new PdfField(Msg("PdfEmail"), form.RequesterEmail ?? string.Empty));
                        ComposeFieldRow(column, row4);

                        if (show("Reason"))
                        {
                            ComposeFieldRow(column, new List<PdfField>
                            {
                                new PdfField(Msg("PdfReason"), form.Reason ?? string.Empty, MinHeight: 44f)
                            });
                        }

                        column.Item().PaddingBottom(12).LineHorizontal(0.5f).LineColor(BorderColor);

                        // 系统明细由 System/Sites/Permissions/Rating 四个栏位分别控制列的显隐
                        ComposeSystemAccountSystemTable(column, names.Systems, show("System"), show("Sites"), show("Permissions"), show("Rating"));

                        if (show("Upload"))
                        {
                            ComposeAttachmentTable(column, form.Attachment);
                        }

                        // 本表单栏位配置的加审键为 AddReview（其他表单为 AddReivew）
                        if (show("AddReview"))
                        {
                            ComposeAddReviewTable(column, form.AddReview);
                        }

                        ComposeReviewRecordTable(column, form.ReviewRecord);
                    });
                });
            });

            return GeneratePdfStream(document);
        }

        // 系统明细：序号 + 可见的系统/厂区/权限列；有评分数据且评分栏位可见时追加评分列
        private void ComposeSystemAccountSystemTable(ColumnDescriptor column, List<SystemAccountSystemPrintDto> systems, bool showSystem, bool showSites, bool showPermissions, bool showRating)
        {
            showRating = showRating && systems.Any(system => system.Rating.HasValue);
            if (!showSystem && !showSites && !showPermissions && !showRating)
            {
                return;
            }

            var columnCount = 1 + (showSystem ? 1 : 0) + (showSites ? 1 : 0) + (showPermissions ? 1 : 0) + (showRating ? 1 : 0);

            column.Item().PaddingBottom(10).Row(row =>
            {
                row.ConstantItem(LabelCellWidth).Element(LabelCell).Text(Msg("PdfSystems")).FontColor(LabelTextColor);
                row.RelativeItem().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(30);
                        if (showSystem) columns.RelativeColumn(2f);
                        if (showSites) columns.RelativeColumn(2.4f);
                        if (showPermissions) columns.RelativeColumn(5f);
                        if (showRating) columns.RelativeColumn(2.4f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(HeaderCell).Text("#").FontColor(LabelTextColor);
                        if (showSystem) header.Cell().Element(HeaderCell).Text(Msg("PdfSystem")).FontColor(LabelTextColor);
                        if (showSites) header.Cell().Element(HeaderCell).Text(Msg("PdfSites")).FontColor(LabelTextColor);
                        if (showPermissions) header.Cell().Element(HeaderCell).Text(Msg("PdfPermissions")).FontColor(LabelTextColor);
                        if (showRating) header.Cell().Element(HeaderCell).AlignCenter().Text(Msg("PdfRating")).FontColor(LabelTextColor);
                    });

                    if (systems.Count == 0)
                    {
                        table.Cell().ColumnSpan((uint)columnCount).Element(BodyCell).AlignCenter().Text(Msg("PdfNoData")).FontColor(MutedTextColor);
                        return;
                    }

                    var index = 1;
                    foreach (var system in systems)
                    {
                        table.Cell().Element(BodyCell).Text(index++.ToString());
                        if (showSystem) table.Cell().Element(BodyCell).Text(system.SystemName);
                        if (showSites) table.Cell().Element(BodyCell).Text(string.Join("、", system.SiteNames));
                        if (showPermissions) table.Cell().Element(BodyCell).Text(string.Join("、", system.PermissionNames));
                        if (showRating)
                        {
                            var cell = table.Cell().Element(BodyCell).AlignCenter();
                            if (system.Rating.HasValue)
                            {
                                var rating = system.Rating.Value;
                                cell.Column(ratingColumn =>
                                {
                                    ratingColumn.Item().AlignCenter().Text(text => AppendRatingStars(text, rating, 10));
                                    ratingColumn.Item().AlignCenter().Text(RatingLabel(rating)).FontSize(8).FontColor(BodyTextColor);
                                });
                            }
                        }
                    }
                });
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

        // 标签格宽度 / 每行第一个值格的固定宽度（保证各行第二个栏位起始位置对齐）
        private const float LabelCellWidth = 66f;
        private const float FirstValueCellWidth = 136f;

        // Width 大于 0 时值格固定宽度（用于跨行对齐），否则按 Weight 分配剩余宽度
        private sealed record PdfField(string Label, string Value, float Weight = 1f, bool Emphasized = false, float MinHeight = 0f, float Width = 0f, string? ValueColor = null);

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

        private static void ComposeFieldRow(ColumnDescriptor column, List<PdfField> fields)
        {
            if (fields.Count == 0)
            {
                return;
            }

            column.Item().PaddingBottom(10).Row(row =>
            {
                foreach (var field in fields)
                {
                    row.ConstantItem(LabelCellWidth).Element(LabelCell).Text(field.Label).FontColor(LabelTextColor);

                    // 指定宽度的值格用于跨行对齐（如表单编号、请假类型），其余按权重分配
                    var valueItem = field.Width > 0
                        ? row.ConstantItem(field.Width)
                        : row.RelativeItem(field.Weight);

                    var text = valueItem.Element(container => ValueCell(container, field.MinHeight))
                                        .Text(field.Value);
                    if (field.Emphasized)
                    {
                        text.FontColor(field.ValueColor ?? EmphasizedColor).SemiBold();
                    }
                }
            });
        }

        private void ComposeAttachmentTable(ColumnDescriptor column, List<FormAttachmentDto> attachments)
        {
            column.Item().PaddingBottom(10).Row(row =>
            {
                row.ConstantItem(LabelCellWidth).Element(LabelCell).Text(Msg("PdfAttachment")).FontColor(LabelTextColor);
                row.RelativeItem().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(30);
                        columns.RelativeColumn();
                        columns.ConstantColumn(90);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(HeaderCell).Text("#").FontColor(LabelTextColor);
                        header.Cell().Element(HeaderCell).Text(Msg("PdfAttachmentName")).FontColor(LabelTextColor);
                        header.Cell().Element(HeaderCell).AlignCenter().Text(Msg("PdfAttachmentSize")).FontColor(LabelTextColor);
                    });

                    if (attachments.Count == 0)
                    {
                        table.Cell().ColumnSpan(3).Element(BodyCell).AlignCenter().Text(Msg("PdfNoData")).FontColor(MutedTextColor);
                        return;
                    }

                    var index = 1;
                    foreach (var attachment in attachments)
                    {
                        table.Cell().Element(BodyCell).Text(index++.ToString());
                        table.Cell().Element(BodyCell).Text(attachment.AttachmentName);
                        table.Cell().Element(BodyCell).AlignCenter().Text($"{attachment.AttachmentSize} KB");
                    }
                });
            });
        }

        private void ComposeReviewRecordTable(ColumnDescriptor column, List<FormReviewRecordDto> reviewRecords)
        {
            column.Item().PaddingTop(6).Text(Msg("PdfReviewRecord")).FontSize(11).SemiBold();

            column.Item().PaddingTop(8).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(30);
                    columns.RelativeColumn(2f);
                    columns.RelativeColumn(2f);
                    columns.RelativeColumn(1.2f);
                    columns.RelativeColumn(4f);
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

        private static IContainer LabelCell(IContainer container)
        {
            return container.Border(0.5f)
                            .BorderColor(BorderColor)
                            .Background(LabelBgColor)
                            .PaddingVertical(5)
                            .PaddingHorizontal(6)
                            .AlignMiddle();
        }

        // minHeight 大于 0 时为多行文本区域
        private static IContainer ValueCell(IContainer container, float minHeight = 0f)
        {
            container = container.Border(0.5f)
                                 .BorderColor(BorderColor)
                                 .PaddingVertical(5)
                                 .PaddingHorizontal(6);
            return minHeight > 0 ? container.MinHeight(minHeight) : container.AlignMiddle();
        }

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
