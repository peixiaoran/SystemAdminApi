using System.Text.Json.Serialization;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Dto;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.FormBusiness.Forms.SealApplication.Dto
{
    /// <summary>
    /// 用印申请单基础信息Dto
    /// </summary>
    public class SealApplicationDto
    {
        /// <summary>
        /// 表单Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long FormId { get; set; }

        /// <summary>
        /// 表单类别Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long FormTypeId { get; set; }

        /// <summary>
        /// 所属规则Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long? RuleId { get; set; }

        /// <summary>
        /// 当前步骤Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long? CurrentStepId { get; set; }

        /// <summary>
        /// 用印申请单号
        /// </summary>
        public string FormNo { get; set; } = string.Empty;

        /// <summary>
        /// 表单状态
        /// </summary>
        public string FormStatus { get; set; } = string.Empty;

        /// <summary>
        /// 表单状态名称
        /// </summary>
        public string FormStatusName { get; set; } = string.Empty;

        /// <summary>
        /// 申请人工号
        /// </summary>
        public string ApplicantUserNo { get; set; } = string.Empty;

        /// <summary>
        /// 申请人姓名
        /// </summary>
        public string ApplicantUserName { get; set; } = string.Empty;

        /// <summary>
        /// 申请单位（部门名称）
        /// </summary>
        public string ApplicantDeptName { get; set; } = string.Empty;

        /// <summary>
        /// 申请日期
        /// </summary>
        public DateOnly ApplicantDate { get; set; }

        /// <summary>
        /// 申请用印法人（DicCode）
        /// </summary>
        public string? SealCompany { get; set; }

        /// <summary>
        /// 申请用印法人名称
        /// </summary>
        public string? SealCompanyName { get; set; }

        /// <summary>
        /// 用印文件名称/份数
        /// </summary>
        public string? SealDocName { get; set; }

        /// <summary>
        /// 印章类别：公司大章
        /// </summary>
        public bool SealOfficial { get; set; }

        /// <summary>
        /// 印章类别：公司小章
        /// </summary>
        public bool SealStamp { get; set; }

        /// <summary>
        /// 印章类别：SIGNING BAR
        /// </summary>
        public bool SealSigningBar { get; set; }

        /// <summary>
        /// 印章类别：合同章
        /// </summary>
        public bool SealContract { get; set; }

        /// <summary>
        /// 印章类别：其他
        /// </summary>
        public bool SealOther { get; set; }

        /// <summary>
        /// 印章类别：其他说明
        /// </summary>
        public string? SealOtherDesc { get; set; }

        /// <summary>
        /// 用印事由：对象
        /// </summary>
        public string? Counterparty { get; set; }

        /// <summary>
        /// 供应商代码
        /// </summary>
        public string? SupplierCode { get; set; }

        /// <summary>
        /// 用印事由：事由
        /// </summary>
        public string? SealReason { get; set; }

        /// <summary>
        /// 是否为合约
        /// </summary>
        public bool? IsContract { get; set; }

        /// <summary>
        /// 法务编号
        /// </summary>
        public string? LegalNo { get; set; }

        /// <summary>
        /// 合约型态：保密协议
        /// </summary>
        public bool ContractTypeConfidential { get; set; }

        /// <summary>
        /// 合约型态：业务/销售服务合约
        /// </summary>
        public bool ContractTypeSales { get; set; }

        /// <summary>
        /// 合约型态：租赁合约
        /// </summary>
        public bool ContractTypeLease { get; set; }

        /// <summary>
        /// 合约型态：维护合约
        /// </summary>
        public bool ContractTypeMaintenance { get; set; }

        /// <summary>
        /// 合约型态：固定资产采购合约
        /// </summary>
        public bool ContractTypeFixedAsset { get; set; }

        /// <summary>
        /// 合约型态：承揽合约
        /// </summary>
        public bool ContractTypeContracting { get; set; }

        /// <summary>
        /// 合约型态：员工劳动合同
        /// </summary>
        public bool ContractTypeLabor { get; set; }

        /// <summary>
        /// 合约型态：供应商合约
        /// </summary>
        public bool ContractTypeSupplier { get; set; }

        /// <summary>
        /// 合约型态：其他
        /// </summary>
        public bool ContractTypeOther { get; set; }

        /// <summary>
        /// 非合约型态：验收单
        /// </summary>
        public bool NonContractAcceptance { get; set; }

        /// <summary>
        /// 非合约型态：海关文件
        /// </summary>
        public bool NonContractCustoms { get; set; }

        /// <summary>
        /// 非合约型态：装箱单
        /// </summary>
        public bool NonContractPacking { get; set; }

        /// <summary>
        /// 非合约型态：发票
        /// </summary>
        public bool NonContractInvoice { get; set; }

        /// <summary>
        /// 非合约型态：对账单
        /// </summary>
        public bool NonContractStatement { get; set; }

        /// <summary>
        /// 非合约型态：其他
        /// </summary>
        public bool NonContractOther { get; set; }

        /// <summary>
        /// 采购单号
        /// </summary>
        public string? PurchaseOrderNo { get; set; }

        /// <summary>
        /// 作废单号
        /// </summary>
        public string? VoidOrderNo { get; set; }

        /// <summary>
        /// 用印地点：当地用印
        /// </summary>
        public bool SealLocationLocal { get; set; }

        /// <summary>
        /// 用印地点：送台北用印
        /// </summary>
        public bool SealLocationTaipei { get; set; }

        /// <summary>
        /// 合同年限
        /// </summary>
        public string? ContractYears { get; set; }

        /// <summary>
        /// 合同期间起
        /// </summary>
        public DateOnly? ContractStartDate { get; set; }

        /// <summary>
        /// 合同期间讫
        /// </summary>
        public DateOnly? ContractEndDate { get; set; }

        /// <summary>
        /// 合同标的物
        /// </summary>
        public string? ContractSubject { get; set; }

        /// <summary>
        /// 合同数量
        /// </summary>
        public decimal? ContractQuantity { get; set; }

        /// <summary>
        /// 合同价款（Monthly 月金额 / Total 总金额）
        /// </summary>
        public string? ContractPriceType { get; set; }

        /// <summary>
        /// 币别（DicCode）
        /// </summary>
        public string? Currency { get; set; }

        /// <summary>
        /// 币别名称
        /// </summary>
        public string? CurrencyName { get; set; }

        /// <summary>
        /// 未税金额
        /// </summary>
        public decimal? AmountExclTax { get; set; }

        /// <summary>
        /// 含税金额
        /// </summary>
        public decimal? AmountInclTax { get; set; }

        /// <summary>
        /// 保证
        /// </summary>
        public string? Guarantee { get; set; }

        /// <summary>
        /// 设备类合同是否已明确验收内容及验收标准
        /// </summary>
        public bool? AcceptanceDefined { get; set; }

        /// <summary>
        /// 需检附资料：合约书
        /// </summary>
        public bool ReqDocContract { get; set; }

        /// <summary>
        /// 需检附资料：规格书
        /// </summary>
        public bool ReqDocSpec { get; set; }

        /// <summary>
        /// 需检附资料：报价单
        /// </summary>
        public bool ReqDocQuotation { get; set; }

        /// <summary>
        /// 需检附资料：验收标准书
        /// </summary>
        public bool ReqDocAcceptance { get; set; }

        /// <summary>
        /// 需检附资料：其他
        /// </summary>
        public bool ReqDocOther { get; set; }

        /// <summary>
        /// 法务确认：合同必备文件是否齐全
        /// </summary>
        public bool? LegalDocsComplete { get; set; }

        /// <summary>
        /// 法务确认：合同金额与提供的申请文件是否一致
        /// </summary>
        public bool? LegalAmountConsistent { get; set; }

        /// <summary>
        /// 法务确认：是否为制式合约
        /// </summary>
        public bool? LegalIsStandardContract { get; set; }

        /// <summary>
        /// 当前步骤是否为保管人步骤
        /// </summary>
        public bool IsCustodianStep { get; set; }

        /// <summary>
        /// 普通附件列表
        /// </summary>
        public List<FormAttachmentDto> Attachment { get; set; } = new List<FormAttachmentDto>();

        /// <summary>
        /// 保管人用印单附件列表
        /// </summary>
        public List<SealCustodianAttachmentDto> CustodianAttachment { get; set; } = new List<SealCustodianAttachmentDto>();

        /// <summary>
        /// 加审人列表
        /// </summary>
        public List<FormAddReviewDto> AddReview { get; set; } = new List<FormAddReviewDto>();

        /// <summary>
        /// 审批记录
        /// </summary>
        public List<FormReviewRecordDto> ReviewRecord { get; set; } = new List<FormReviewRecordDto>();

        /// <summary>
        /// 栏位权限
        /// </summary>
        public List<StepFieldPermissionDto> StepFieldPermission { get; set; } = new List<StepFieldPermissionDto>();
    }
}
