using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.Forms.SealApplication.Dto;
using SystemAdmin.Model.FormBusiness.Forms.SealApplication.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Repository.FormBusiness.Forms
{
    /// <summary>
    /// 用印申请单数据访问
    /// </summary>
    public class SealApplicationRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;
        private readonly FormManager _formManager;

        public SealApplicationRepository(SqlSugarScope db, Language lang, FormManager formManager)
        {
            _db = db;
            _lang = lang;
            _formManager = formManager;
        }

        /// <summary>
        /// 初始化用印申请单
        /// </summary>
        public async Task<int> InitSealApplication(SealApplicationEntity entity)
        {
            return await _db.Insertable(entity).ExecuteCommandAsync();
        }

        /// <summary>
        /// 保存用印申请单
        /// </summary>
        public async Task<int> SaveSealApplication(SealApplicationEntity entity)
        {
            var count = await _db.Updateable(entity)
                                 .IgnoreColumns(seal => new
                                 {
                                     seal.FormId,
                                     seal.CreatedBy,
                                     seal.CreatedDate,
                                 }).Where(seal => seal.FormId == entity.FormId)
                                 .ExecuteCommandAsync();

            var currency = string.IsNullOrWhiteSpace(entity.Currency)
                ? null
                : await _db.Queryable<CurrencyInfoEntity>()
                           .With(SqlWith.NoLock)
                           .Where(item => item.CurrencyCode == entity.Currency)
                           .FirstAsync();

            await _formManager.SaveFormSearch(entity.FormId,
                                              [entity.SealDocName,
                                               entity.Counterparty,
                                               entity.SupplierCode,
                                               entity.SealReason,
                                               entity.LegalNo,
                                               entity.PurchaseOrderNo,
                                               entity.VoidOrderNo,
                                               entity.ContractSubject,
                                               entity.Guarantee,
                                               entity.Currency,
                                               currency?.CurrencyNameCn,
                                               currency?.CurrencyNameEn],
                                              [("SealCompany", entity.SealCompany)]);

            return count;
        }

        /// <summary>
        /// 查询用印申请单下拉选项（用印法人、币别）
        /// </summary>
        public async Task<SealDropDto> GetSealDrop()
        {
            var dicList = await _db.Queryable<DictionaryInfoEntity>()
                                   .With(SqlWith.NoLock)
                                   .Where(dic => dic.DicType == "SealCompany")
                                   .OrderBy(dic => dic.SortOrder)
                                   .ToListAsync();

            var isChinese = _lang.Locale == "zh-CN";
            var currencyList = await _db.Queryable<CurrencyInfoEntity>()
                                        .With(SqlWith.NoLock)
                                        .OrderBy(currency => currency.SortOrder)
                                        .Select(currency => new SealOptionDto
                                        {
                                            Code = currency.CurrencyCode,
                                            Name = isChinese ? currency.CurrencyNameCn : currency.CurrencyNameEn,
                                        }).ToListAsync();

            return new SealDropDto
            {
                CompanyList = dicList.Where(dic => dic.DicType == "SealCompany")
                                     .Select(dic => new SealOptionDto
                                     {
                                         Code = dic.DicCode,
                                         Name = isChinese ? dic.DicNameCn : dic.DicNameEn,
                                     }).ToList(),
                CurrencyList = currencyList,
            };
        }

        /// <summary>
        /// 查询用印申请单明细
        /// </summary>
        public async Task<SealApplicationDto?> GetSealApplication(long formId)
        {
            var dto = await _db.Queryable<FormInstanceEntity>()
                               .With(SqlWith.NoLock)
                               .InnerJoin<SealApplicationEntity>((form, seal) => form.FormId == seal.FormId)
                               .InnerJoin<UserInfoEntity>((form, seal, user) => form.ApplicantUserId == user.UserId)
                               .InnerJoin<DepartmentInfoEntity>((form, seal, user, dept) => user.DepartmentId == dept.DepartmentId)
                               .LeftJoin<DictionaryInfoEntity>((form, seal, user, dept, statusDic) => statusDic.DicType == "FormStatus" && form.FormStatus == statusDic.DicCode)
                               .Where((form, seal, user, dept, statusDic) => form.FormId == formId)
                               .Select((form, seal, user, dept, statusDic) => new SealApplicationDto
                               {
                                   FormId = form.FormId,
                                   FormTypeId = form.FormTypeId,
                                   RuleId = form.RuleId,
                                   CurrentStepId = form.CurrentStepId,
                                   FormNo = form.FormNo,
                                   FormStatus = form.FormStatus,
                                   FormStatusName = _lang.Locale == "zh-CN"
                                                    ? statusDic.DicNameCn
                                                    : statusDic.DicNameEn,
                                   ApplicantUserNo = user.UserNo,
                                   ApplicantUserName = _lang.Locale == "zh-CN"
                                                      ? user.UserNameCn
                                                      : user.UserNameEn,
                                   ApplicantDeptName = _lang.Locale == "zh-CN"
                                                      ? dept.DepartmentNameCn
                                                      : dept.DepartmentNameEn,
                                   ApplicantDate = form.ApplicantDate,
                                   SealCompany = seal.SealCompany,
                                   SealDocName = seal.SealDocName,
                                   SealOfficial = seal.SealOfficial,
                                   SealStamp = seal.SealStamp,
                                   SealSigningBar = seal.SealSigningBar,
                                   SealContract = seal.SealContract,
                                   SealOther = seal.SealOther,
                                   SealOtherDesc = seal.SealOtherDesc,
                                   Counterparty = seal.Counterparty,
                                   SupplierCode = seal.SupplierCode,
                                   SealReason = seal.SealReason,
                                   IsContract = seal.IsContract,
                                   LegalNo = seal.LegalNo,
                                   ContractTypeConfidential = seal.ContractTypeConfidential,
                                   ContractTypeSales = seal.ContractTypeSales,
                                   ContractTypeLease = seal.ContractTypeLease,
                                   ContractTypeMaintenance = seal.ContractTypeMaintenance,
                                   ContractTypeFixedAsset = seal.ContractTypeFixedAsset,
                                   ContractTypeContracting = seal.ContractTypeContracting,
                                   ContractTypeLabor = seal.ContractTypeLabor,
                                   ContractTypeSupplier = seal.ContractTypeSupplier,
                                   ContractTypeOther = seal.ContractTypeOther,
                                   NonContractAcceptance = seal.NonContractAcceptance,
                                   NonContractCustoms = seal.NonContractCustoms,
                                   NonContractPacking = seal.NonContractPacking,
                                   NonContractInvoice = seal.NonContractInvoice,
                                   NonContractStatement = seal.NonContractStatement,
                                   NonContractOther = seal.NonContractOther,
                                   PurchaseOrderNo = seal.PurchaseOrderNo,
                                   VoidOrderNo = seal.VoidOrderNo,
                                   SealLocationLocal = seal.SealLocationLocal,
                                   SealLocationTaipei = seal.SealLocationTaipei,
                                   ContractYears = seal.ContractYears,
                                   ContractStartDate = seal.ContractStartDate,
                                   ContractEndDate = seal.ContractEndDate,
                                   ContractSubject = seal.ContractSubject,
                                   ContractQuantity = seal.ContractQuantity,
                                   ContractPriceType = seal.ContractPriceType,
                                   Currency = seal.Currency,
                                   AmountExclTax = seal.AmountExclTax,
                                   AmountInclTax = seal.AmountInclTax,
                                   Guarantee = seal.Guarantee,
                                   AcceptanceDefined = seal.AcceptanceDefined,
                                   ReqDocContract = seal.ReqDocContract,
                                   ReqDocSpec = seal.ReqDocSpec,
                                   ReqDocQuotation = seal.ReqDocQuotation,
                                   ReqDocAcceptance = seal.ReqDocAcceptance,
                                   ReqDocOther = seal.ReqDocOther,
                                   LegalDocsComplete = seal.LegalDocsComplete,
                                   LegalAmountConsistent = seal.LegalAmountConsistent,
                                   LegalIsStandardContract = seal.LegalIsStandardContract,
                               }).FirstAsync();

            if (dto == null)
            {
                return null;
            }

            var isChinese = _lang.Locale == "zh-CN";

            if (!string.IsNullOrEmpty(dto.SealCompany))
            {
                dto.SealCompanyName = await _db.Queryable<DictionaryInfoEntity>()
                                               .With(SqlWith.NoLock)
                                               .Where(dic => dic.DicType == "SealCompany" && dic.DicCode == dto.SealCompany)
                                               .Select(dic => isChinese ? dic.DicNameCn : dic.DicNameEn)
                                               .FirstAsync();
            }

            if (!string.IsNullOrEmpty(dto.Currency))
            {
                dto.CurrencyName = await _db.Queryable<CurrencyInfoEntity>()
                                            .With(SqlWith.NoLock)
                                            .Where(currency => currency.CurrencyCode == dto.Currency)
                                            .Select(currency => isChinese ? currency.CurrencyNameCn : currency.CurrencyNameEn)
                                            .FirstAsync();
            }

            if (dto.CurrentStepId.HasValue)
            {
                var step = await _db.Queryable<WorkflowStepEntity>()
                                    .With(SqlWith.NoLock)
                                    .Where(step => step.StepId == dto.CurrentStepId.Value)
                                    .Select(step => new { step.StepNameCn, step.StepNameEn })
                                    .FirstAsync();

                dto.IsCustodianStep = step != null && (IsCustodianStepName(step.StepNameCn) || IsCustodianStepName(step.StepNameEn));
            }

            return dto;
        }

        /// <summary>
        /// 查询保管人用印单附件列表
        /// </summary>
        public async Task<List<SealCustodianAttachmentDto>> GetCustodianAttachmentList(long formId)
        {
            return await _db.Queryable<SealCustodianAttachmentEntity>()
                            .With(SqlWith.NoLock)
                            .Where(attachment => attachment.FormId == formId)
                            .OrderBy(attachment => attachment.CreatedDate)
                            .OrderBy(attachment => attachment.AttachmentId)
                            .Select(attachment => new SealCustodianAttachmentDto
                            {
                                AttachmentId = attachment.AttachmentId,
                                FormId = attachment.FormId,
                                AttachmentName = attachment.AttachmentName,
                                AttachmentPath = attachment.AttachmentPath,
                                AttachmentSize = attachment.AttachmentSize,
                            })
                            .ToListAsync();
        }

        /// <summary>
        /// 新增保管人用印单附件
        /// </summary>
        public async Task<int> InsertCustodianAttachments(List<SealCustodianAttachmentEntity> entities)
        {
            return await _db.Insertable(entities).ExecuteCommandAsync();
        }

        /// <summary>
        /// 查询单笔保管人用印单附件
        /// </summary>
        public async Task<SealCustodianAttachmentEntity?> GetCustodianAttachment(long attachmentId)
        {
            return await _db.Queryable<SealCustodianAttachmentEntity>()
                            .With(SqlWith.NoLock)
                            .Where(attachment => attachment.AttachmentId == attachmentId)
                            .FirstAsync();
        }

        /// <summary>
        /// 删除保管人用印单附件
        /// </summary>
        public async Task<int> DeleteCustodianAttachment(long attachmentId)
        {
            return await _db.Deleteable<SealCustodianAttachmentEntity>()
                            .Where(attachment => attachment.AttachmentId == attachmentId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 查询表单当前流程状态（当前步骤、是否起始步骤、是否保管人步骤）
        /// </summary>
        public async Task<SealFlowState> GetFlowState(long formId)
        {
            var instance = await _db.Queryable<FormInstanceEntity>()
                                    .With(SqlWith.NoLock)
                                    .Where(form => form.FormId == formId)
                                    .Select(form => new { form.FormStatus, form.CurrentStepId })
                                    .FirstAsync();

            if (instance == null)
            {
                return new SealFlowState();
            }

            var state = new SealFlowState
            {
                FormStatus = instance.FormStatus,
                CurrentStepId = instance.CurrentStepId,
            };

            if (instance.CurrentStepId.HasValue)
            {
                var step = await _db.Queryable<WorkflowStepEntity>()
                                    .With(SqlWith.NoLock)
                                    .Where(step => step.StepId == instance.CurrentStepId.Value)
                                    .Select(step => new { step.StepNameCn, step.StepNameEn, step.IsStartStep })
                                    .FirstAsync();

                if (step != null)
                {
                    state.IsStartStep = step.IsStartStep == 1;
                    state.IsCustodianStep = IsCustodianStepName(step.StepNameCn) || IsCustodianStepName(step.StepNameEn);
                }
            }

            return state;
        }

        /// <summary>
        /// 步骤名称是否为保管人步骤（旧系统状态 10287/10353，由流程配置的步骤名识别）
        /// </summary>
        public static bool IsCustodianStepName(string? stepName)
        {
            return !string.IsNullOrWhiteSpace(stepName)
                && (stepName.Contains("保管") || stepName.Contains("custodian", StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// 用印申请单当前流程状态
    /// </summary>
    public class SealFlowState
    {
        /// <summary>
        /// 表单状态
        /// </summary>
        public string FormStatus { get; set; } = string.Empty;

        /// <summary>
        /// 当前步骤Id
        /// </summary>
        public long? CurrentStepId { get; set; }

        /// <summary>
        /// 是否起始步骤
        /// </summary>
        public bool IsStartStep { get; set; }

        /// <summary>
        /// 是否保管人步骤
        /// </summary>
        public bool IsCustodianStep { get; set; }
    }
}
