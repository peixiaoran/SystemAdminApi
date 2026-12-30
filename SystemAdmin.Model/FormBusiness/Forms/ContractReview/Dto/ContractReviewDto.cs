using System.Text.Json.Serialization;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Dto;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.FormBusiness.Forms.ContractReview.Dto
{
    /// <summary>
    /// 合同评审表明细
    /// </summary>
    public class ContractReviewDto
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
        /// 当前步骤Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long? CurrentStepId { get; set; }

        /// <summary>
        /// 规则Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long? RuleId { get; set; }

        /// <summary>
        /// 表单编号
        /// </summary>
        public string FormNo { get; set; } = string.Empty;

        /// <summary>
        /// 表单状态
        /// </summary>
        public string FormStatus { get; set; } = string.Empty;

        /// <summary>
        /// 申请人工号
        /// </summary>
        public string ApplicantUserNo { get; set; } = string.Empty;

        /// <summary>
        /// 申请人姓名
        /// </summary>
        public string ApplicantUserName { get; set; } = string.Empty;

        /// <summary>
        /// 申请部门
        /// </summary>
        public string ApplicantDeptName { get; set; } = string.Empty;

        /// <summary>
        /// 申请日期
        /// </summary>
        public DateOnly ApplicantDate { get; set; }

        /// <summary>
        /// 生产厂区
        /// </summary>
        public string? ProductionSite { get; set; }

        /// <summary>
        /// 合同
        /// </summary>
        public string? ContractName { get; set; }

        /// <summary>
        /// 合同/订单编号
        /// </summary>
        public string? OrderNo { get; set; }

        /// <summary>
        /// 客户名称
        /// </summary>
        public string? CustomerName { get; set; }

        /// <summary>
        /// 专案名称
        /// </summary>
        public string? ProjectName { get; set; }

        /// <summary>
        /// 规格/型号
        /// </summary>
        public string? Specification { get; set; }

        /// <summary>
        /// 交付数量
        /// </summary>
        public int? DeliveryQuantity { get; set; }

        /// <summary>
        /// 交货日期
        /// </summary>
        public DateOnly? DeliveryDate { get; set; }

        /// <summary>
        /// 合同/订单要求
        /// </summary>
        public string? Requirements { get; set; }

        /// <summary>
        /// 当前是否为加审步骤
        /// </summary>
        public bool IsAddReviewStep { get; set; }

        /// <summary>
        /// 生产厂区选项
        /// </summary>
        public List<ContractSiteDto> Sites { get; set; } = [];

        /// <summary>
        /// 部门加审顺序范围
        /// </summary>
        public List<ContractReviewGroup> ReviewGroups { get; set; } = [];

        /// <summary>
        /// 加审人员
        /// </summary>
        public List<FormAddReviewDto> AddReview { get; set; } = [];

        /// <summary>
        /// 附件
        /// </summary>
        public List<FormAttachmentDto> Attachment { get; set; } = [];

        /// <summary>
        /// 审批记录
        /// </summary>
        public List<FormReviewRecordDto> ReviewRecord { get; set; } = [];

        /// <summary>
        /// 步骤控件权限
        /// </summary>
        public List<StepFieldPermissionDto> StepFieldPermission { get; set; } = [];
    }

    public record ContractReviewGroup(string Key, int FirstOrder, int Capacity);

    public class ContractSiteDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }
}
