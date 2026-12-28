using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SqlSugar;
using System.Text.RegularExpressions;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Dto;
using SystemAdmin.Model.FormBusiness.Forms.SealApplication.Commands;
using SystemAdmin.Model.FormBusiness.Forms.SealApplication.Dto;
using SystemAdmin.Model.FormBusiness.Forms.SealApplication.Entity;
using SystemAdmin.Repository.FormBusiness.Forms;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Service.FormBusiness.Forms
{
    /// <summary>
    /// 用印申请单业务逻辑
    /// </summary>
    public class SealApplicationService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<SealApplicationService> _logger;
        private readonly SqlSugarScope _db;
        private readonly FormPermissionChecker _formChecker;
        private readonly SealApplicationRepository _sealApplication;
        private readonly FormManager _formmanger;
        private readonly LocalizationService _localization;
        private readonly FileUploadOptions _attachmentUpload;
        private readonly MinioService _minioService;
        private readonly string _form = "FormBusiness.Forms.";

        // 法务编号/作废单号：英数字、短横线、空格；供应商代码/保证：英数字与中文；采购单号：再加上空格与短横线
        private const string REGEX_CODE_WITH_DASH = @"^[A-Za-z0-9\s-]+$";
        private const string REGEX_CODE_WITH_CHINESE = @"^[A-Za-z0-9\u4e00-\u9fa5]+$";
        private const string REGEX_PO_NO = @"^[A-Za-z0-9\u4e00-\u9fa5\s-]+$";

        public SealApplicationService(CurrentUser loginuser, ILogger<SealApplicationService> logger, SqlSugarScope db, FormPermissionChecker formchecker, SealApplicationRepository sealApplication, FormManager formmanger, LocalizationService localization, IOptions<FileUploadOptions> attachmentUpload, MinioService minioService)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _formChecker = formchecker;
            _sealApplication = sealApplication;
            _formmanger = formmanger;
            _localization = localization;
            _attachmentUpload = attachmentUpload.Value;
            _minioService = minioService;
        }

        /// <summary>
        /// 查询用印申请单下拉选项
        /// </summary>
        public async Task<Result<SealDropDto>> GetSealDrop()
        {
            var drop = await _sealApplication.GetSealDrop();
            return Result<SealDropDto>.Ok(drop);
        }

        /// <summary>
        /// 初始化用印申请单
        /// </summary>
        public async Task<Result<SealApplicationDto>> InitSealApplication(string formTypeId)
        {
            var formId = await _db.ExecuteInTranAsync(async () =>
            {
                var newFormId = await _formmanger.InitFormInstance(long.Parse(formTypeId));

                var entity = new SealApplicationEntity
                {
                    FormId = long.Parse(newFormId),
                    IsContract = false,
                    CreatedBy = _loginuser.UserId,
                    CreatedDate = DateTime.Now
                };

                await _sealApplication.InitSealApplication(entity);
                await _formmanger.MatchWorkflowRule(long.Parse(newFormId));
                return newFormId;
            });

            var dto = await _sealApplication.GetSealApplication(long.Parse(formId));
            if (dto == null)
            {
                return Result<SealApplicationDto>.Failure(400, _localization.ReturnMsg($"{_form}SaveFailed"));
            }

            await FillCommonAsync(dto, "Review", includeReview: true);
            return Result<SealApplicationDto>.Ok(dto);
        }

        /// <summary>
        /// 查询用印申请单明细
        /// </summary>
        public async Task<Result<SealApplicationDto>> GetSealApplication(string formId, string type)
        {
            var id = long.Parse(formId);
            var isCan = await _formChecker.CanView(id, type);
            if (!isCan)
            {
                return Result<SealApplicationDto>.Failure(400, _localization.ReturnMsg($"{_form}NotCanView"));
            }

            var dto = await _sealApplication.GetSealApplication(id);
            if (dto == null)
            {
                return Result<SealApplicationDto>.Failure(400, _localization.ReturnMsg($"{_form}NotCanView"));
            }

            await FillCommonAsync(dto, type, includeReview: true);
            return Result<SealApplicationDto>.Ok(dto);
        }

        /// <summary>
        /// 保存用印申请单
        /// </summary>
        public async Task<Result<int>> SaveSealApplication(SealApplicationSave save)
        {
            var entity = BuildEntity(save);
            entity.ModifiedBy = _loginuser.UserId;
            entity.ModifiedDate = DateTime.Now;
            var count = await _db.ExecuteInTranAsync(async () =>
            {
                var savedCount = await _sealApplication.SaveSealApplication(entity);
                await _formmanger.SaveFormInstance(entity.FormId);
                return savedCount;
            });

            return count >= 1
                ? Result<int>.Ok(count, _localization.ReturnMsg($"{_form}SaveSuccess"))
                : Result<int>.Failure(400, _localization.ReturnMsg($"{_form}SaveFailed"));
        }

        /// <summary>
        /// 用印申请单送审校验：申请人步骤做必填/格式检核；保管人步骤须已上传用印单
        /// </summary>
        public async Task<Result<bool>> ValidateSealApplication(SealApplicationSave save)
        {
            var formId = long.Parse(save.FormId);
            var state = await _sealApplication.GetFlowState(formId);

            // 未配置流程（CurrentStepId 为空）或待送审/起始步骤均视为申请人步骤
            var isApplicantStep = state.CurrentStepId == null
                                  || state.IsStartStep
                                  || state.FormStatus == FormStatus.PendingSubmit.ToEnumString();

            if (isApplicantStep)
            {
                var applicantResult = ValidateApplicantStep(save);
                if (!applicantResult.Succeeded)
                {
                    return applicantResult;
                }

                // 未配置流程步骤（CurrentStepId 为空）时页面同样显示保管人上传控件，送审前必须上传
                if (state.CurrentStepId == null && !await HasCustodianAttachmentAsync(formId))
                {
                    return Result<bool>.Failure(400, _localization.ReturnMsg($"{_form}SealCustodianFileRequired"));
                }

                return applicantResult;
            }

            // 保管人签核节点必须先上传用印单
            if (state.IsCustodianStep && !await HasCustodianAttachmentAsync(formId))
            {
                return Result<bool>.Failure(400, _localization.ReturnMsg($"{_form}SealCustodianFileRequired"));
            }

            return Result<bool>.Ok(true);
        }

        /// <summary>
        /// 上传保管人用印单附件
        /// </summary>
        public async Task<Result<List<SealCustodianAttachmentDto>>> UploadCustodianAttachment(string formId, List<IFormFile> files)
        {
            if (!long.TryParse(formId, out var parsedFormId))
            {
                return Result<List<SealCustodianAttachmentDto>>.Failure(400, _localization.ReturnMsg($"{_form}NotCanView"));
            }

            if (files == null || files.Count == 0)
            {
                return Result<List<SealCustodianAttachmentDto>>.Failure(400, _localization.ReturnMsg($"{_form}AttachmentNotNull"));
            }

            foreach (var file in files)
            {
                if (file == null || file.Length == 0)
                {
                    return Result<List<SealCustodianAttachmentDto>>.Failure(400, _localization.ReturnMsg($"{_form}AttachmentNotNull"));
                }

                var extension = Path.GetExtension(file.FileName)?.ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(extension) || !_attachmentUpload.AllowExtensions.Contains(extension))
                {
                    return Result<List<SealCustodianAttachmentDto>>.Failure(400, _localization.ReturnMsg($"{_form}AttachmentExtensionNotAllow"));
                }
            }

            var uploadResults = await Task.WhenAll(files.Select(async file =>
            {
                using var stream = file.OpenReadStream();
                var path = await _minioService.UploadFile(file.FileName, stream, file.ContentType);
                return (file, path);
            }));

            var entities = uploadResults.Select(result => new SealCustodianAttachmentEntity
            {
                AttachmentId = SnowFlakeSingle.Instance.NextId(),
                FormId = parsedFormId,
                AttachmentName = result.file.FileName,
                AttachmentPath = result.path,
                AttachmentSize = (int)(result.file.Length / 1024),
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now,
            }).ToList();

            await _db.ExecuteInTranAsync(async () =>
            {
                await _sealApplication.InsertCustodianAttachments(entities);
            });

            var dtoList = entities.Select(entity => new SealCustodianAttachmentDto
            {
                AttachmentId = entity.AttachmentId,
                FormId = entity.FormId,
                AttachmentName = entity.AttachmentName,
                AttachmentPath = entity.AttachmentPath,
                AttachmentSize = entity.AttachmentSize,
            }).ToList();

            return Result<List<SealCustodianAttachmentDto>>.Ok(dtoList, _localization.ReturnMsg($"{_form}UploadSuccess"));
        }

        /// <summary>
        /// 删除保管人用印单附件
        /// </summary>
        public async Task<Result<int>> DeleteCustodianAttachment(string attachmentId)
        {
            if (!long.TryParse(attachmentId, out var parsedAttachmentId))
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_form}AttachmentIdNotNull"));
            }

            var entity = await _sealApplication.GetCustodianAttachment(parsedAttachmentId);
            if (entity == null)
            {
                return Result<int>.Ok(0, "");
            }

            var count = await _sealApplication.DeleteCustodianAttachment(parsedAttachmentId);
            if (count > 0 && !string.IsNullOrWhiteSpace(entity.AttachmentPath))
            {
                await _minioService.DeleteFile(entity.AttachmentPath);
            }

            return Result<int>.Ok(count, "");
        }

        #region 内部辅助

        /// <summary>
        /// 附加附件、审批记录与栏位权限
        /// </summary>
        private async Task FillCommonAsync(SealApplicationDto dto, string type, bool includeReview)
        {
            dto.Attachment = await _formmanger.GetAttachmentList(dto.FormId);
            dto.CustodianAttachment = await _sealApplication.GetCustodianAttachmentList(dto.FormId);
            dto.AddReview = await _formmanger.GetAddReviewList(dto.FormId);
            dto.ReviewRecord = includeReview
                ? await _formmanger.GetReviewRecordList(dto.FormId)
                : new List<FormReviewRecordDto>();

            // 未配置流程时（无当前步骤）不返回步骤栏位权限，前端按未配置默认全部可见可编辑
            dto.StepFieldPermission = dto.CurrentStepId == null
                ? new List<StepFieldPermissionDto>()
                : await _formmanger.GetStepFieldPermissionList(dto.FormId, _loginuser.UserId, type);
        }

        /// <summary>
        /// 将保存指令转换为实体；非合约时清空合约专属字段，合约时金额空值默认存 0
        /// </summary>
        private static SealApplicationEntity BuildEntity(SealApplicationSave save)
        {
            var isContract = save.IsContract == true;
            var isNonContract = save.IsContract == false;

            return new SealApplicationEntity
            {
                FormId = long.Parse(save.FormId),
                SealCompany = save.SealCompany,
                SealDocName = save.SealDocName,
                SealOfficial = save.SealOfficial,
                SealStamp = save.SealStamp,
                SealSigningBar = save.SealSigningBar,
                SealContract = save.SealContract,
                SealOther = save.SealOther,
                SealOtherDesc = save.SealOtherDesc,
                Counterparty = save.Counterparty,
                SealReason = save.SealReason,
                IsContract = save.IsContract,
                VoidOrderNo = save.VoidOrderNo,
                ReqDocContract = save.ReqDocContract,
                ReqDocSpec = save.ReqDocSpec,
                ReqDocQuotation = save.ReqDocQuotation,
                ReqDocAcceptance = save.ReqDocAcceptance,
                ReqDocOther = save.ReqDocOther,
                LegalDocsComplete = save.LegalDocsComplete,
                LegalAmountConsistent = save.LegalAmountConsistent,
                LegalIsStandardContract = save.LegalIsStandardContract,
                // 非合约专属
                NonContractAcceptance = isNonContract && save.NonContractAcceptance,
                NonContractCustoms = isNonContract && save.NonContractCustoms,
                NonContractPacking = isNonContract && save.NonContractPacking,
                NonContractInvoice = isNonContract && save.NonContractInvoice,
                NonContractStatement = isNonContract && save.NonContractStatement,
                NonContractOther = isNonContract && save.NonContractOther,
                // 合约专属
                SupplierCode = isContract ? save.SupplierCode : null,
                PurchaseOrderNo = isContract ? save.PurchaseOrderNo : null,
                LegalNo = isContract ? save.LegalNo : null,
                ContractTypeConfidential = isContract && save.ContractTypeConfidential,
                ContractTypeSales = isContract && save.ContractTypeSales,
                ContractTypeLease = isContract && save.ContractTypeLease,
                ContractTypeMaintenance = isContract && save.ContractTypeMaintenance,
                ContractTypeFixedAsset = isContract && save.ContractTypeFixedAsset,
                ContractTypeContracting = isContract && save.ContractTypeContracting,
                ContractTypeLabor = isContract && save.ContractTypeLabor,
                ContractTypeSupplier = isContract && save.ContractTypeSupplier,
                ContractTypeOther = isContract && save.ContractTypeOther,
                SealLocationLocal = isContract && save.SealLocationLocal,
                SealLocationTaipei = isContract && save.SealLocationTaipei,
                ContractYears = isContract ? save.ContractYears : null,
                ContractStartDate = isContract ? save.ContractStartDate : null,
                ContractEndDate = isContract ? save.ContractEndDate : null,
                ContractSubject = isContract ? save.ContractSubject : null,
                ContractQuantity = isContract ? save.ContractQuantity : null,
                ContractPriceType = isContract ? save.ContractPriceType : null,
                Currency = isContract ? save.Currency : null,
                AmountExclTax = isContract ? save.AmountExclTax : null,
                AmountInclTax = isContract ? save.AmountInclTax : null,
                Guarantee = isContract ? save.Guarantee : null,
                AcceptanceDefined = isContract ? save.AcceptanceDefined : null,
            };
        }

        /// <summary>
        /// 申请人步骤：格式校验（依序，遇第一个错误即返回）→ 必填校验
        /// </summary>
        private Result<bool> ValidateApplicantStep(SealApplicationSave save)
        {
            // 1. 格式校验
            if (save.IsContract == true)
            {
                if (string.IsNullOrEmpty(save.LegalNo))
                    return Fail("SealLegalNoRequired");
                if (!Regex.IsMatch(save.LegalNo, REGEX_CODE_WITH_DASH))
                    return Fail("SealLegalNoInvalid");
            }

            if (!string.IsNullOrEmpty(save.SupplierCode) && !Regex.IsMatch(save.SupplierCode.Trim(), REGEX_CODE_WITH_CHINESE))
                return Fail("SealSupplierCodeInvalid");

            if (save.ContractTypeFixedAsset || save.ContractTypeContracting)
            {
                if (string.IsNullOrEmpty(save.PurchaseOrderNo))
                    return Fail("SealPurchaseOrderNoRequired");
                if (!Regex.IsMatch(save.PurchaseOrderNo.Trim(), REGEX_PO_NO))
                    return Fail("SealPurchaseOrderNoInvalid");
            }

            if (!string.IsNullOrEmpty(save.VoidOrderNo) && !Regex.IsMatch(save.VoidOrderNo.Trim(), REGEX_CODE_WITH_DASH))
                return Fail("SealVoidOrderNoInvalid");

            if (save.IsContract == true && !string.IsNullOrEmpty(save.Guarantee) && !Regex.IsMatch(save.Guarantee.Trim(), REGEX_CODE_WITH_CHINESE))
                return Fail("SealGuaranteeInvalid");

            if (save.IsContract == true && !save.SealLocationLocal && !save.SealLocationTaipei)
                return Fail("SealLocationRequired");

            if (save.IsContract == true && !HasContractType(save))
                return Fail("SealContractTypeRequired");

            if (save.IsContract == false && !HasNonContractType(save))
                return Fail("SealNonContractTypeRequired");

            // 2. 必填校验
            if (string.IsNullOrWhiteSpace(save.SealCompany))
                return Fail("SealCompanyRequired");
            if (string.IsNullOrWhiteSpace(save.SealDocName))
                return Fail("SealDocNameRequired");
            if (string.IsNullOrWhiteSpace(save.Counterparty))
                return Fail("SealCounterpartyRequired");
            if (string.IsNullOrWhiteSpace(save.SealReason))
                return Fail("SealReasonRequired");
            if (save.SealOther && string.IsNullOrWhiteSpace(save.SealOtherDesc))
                return Fail("SealOtherDescRequired");
            if (save.IsContract == null)
                return Fail("SealIsContractRequired");
            if (save.IsContract == true && string.IsNullOrWhiteSpace(save.Currency))
                return Fail("SealCurrencyRequired");

            if (save.IsContract == true)
            {
                if (string.IsNullOrWhiteSpace(save.ContractSubject))
                    return Fail("SealContractSubjectRequired");
                if (string.IsNullOrWhiteSpace(save.ContractYears))
                    return Fail("SealContractYearsRequired");
                if (!save.ContractStartDate.HasValue || !save.ContractEndDate.HasValue)
                    return Fail("SealContractPeriodRequired");
                if (!save.ContractQuantity.HasValue)
                    return Fail("SealContractQuantityRequired");
                if (string.IsNullOrWhiteSpace(save.ContractPriceType))
                    return Fail("SealContractPriceTypeRequired");
                if (!save.AmountExclTax.HasValue)
                    return Fail("SealAmountExclTaxRequired");
                if (!save.AmountInclTax.HasValue)
                    return Fail("SealAmountInclTaxRequired");
                if (string.IsNullOrWhiteSpace(save.Guarantee))
                    return Fail("SealGuaranteeRequired");
                if (!save.AcceptanceDefined.HasValue)
                    return Fail("SealAcceptanceDefinedRequired");
            }
            if (!save.ReqDocContract && !save.ReqDocSpec && !save.ReqDocQuotation && !save.ReqDocAcceptance && !save.ReqDocOther)
                return Fail("SealRequiredDocsRequired");

            return Result<bool>.Ok(true);
        }

        private static bool HasContractType(SealApplicationSave save)
        {
            return save.ContractTypeConfidential || save.ContractTypeSales || save.ContractTypeLease
                || save.ContractTypeMaintenance || save.ContractTypeFixedAsset || save.ContractTypeContracting
                || save.ContractTypeLabor || save.ContractTypeSupplier || save.ContractTypeOther;
        }

        private static bool HasNonContractType(SealApplicationSave save)
        {
            return save.NonContractAcceptance || save.NonContractCustoms || save.NonContractPacking
                || save.NonContractInvoice || save.NonContractStatement || save.NonContractOther;
        }

        private async Task<bool> HasCustodianAttachmentAsync(long formId)
        {
            var attachments = await _sealApplication.GetCustodianAttachmentList(formId);
            return attachments.Count > 0;
        }

        private Result<bool> Fail(string messageKey)
        {
            return Result<bool>.Failure(400, _localization.ReturnMsg($"{_form}{messageKey}"));
        }

        #endregion
    }
}
