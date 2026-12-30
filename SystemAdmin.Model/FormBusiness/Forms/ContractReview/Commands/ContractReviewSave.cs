using System.ComponentModel.DataAnnotations;

namespace SystemAdmin.Model.FormBusiness.Forms.ContractReview.Commands
{
    /// <summary>
    /// 保存合同评审表
    /// </summary>
    public class ContractReviewSave
    {
        /// <summary>
        /// 表单Id
        /// </summary>
        public string FormId { get; set; } = string.Empty;

        /// <summary>
        /// 页面步骤Id
        /// </summary>
        public string? CurrentStepId { get; set; }

        /// <summary>
        /// 生产厂区
        /// </summary>
        [MaxLength(30)]
        public string? ProductionSite { get; set; }

        /// <summary>
        /// 合同
        /// </summary>
        [MaxLength(250)]
        public string? ContractName { get; set; }

        /// <summary>
        /// 合同/订单编号
        /// </summary>
        [MaxLength(100)]
        public string? OrderNo { get; set; }

        /// <summary>
        /// 客户名称
        /// </summary>
        [MaxLength(250)]
        public string? CustomerName { get; set; }

        /// <summary>
        /// 专案名称
        /// </summary>
        [MaxLength(250)]
        public string? ProjectName { get; set; }

        /// <summary>
        /// 规格/型号
        /// </summary>
        [MaxLength(250)]
        public string? Specification { get; set; }

        /// <summary>
        /// 交付数量
        /// </summary>
        [Range(0, int.MaxValue)]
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
        /// 加审人，未传时保留原名单
        /// </summary>
        public List<ContractReviewer>? AddReview { get; set; }
    }

    public record ContractReviewer(string UserId, int SortOrder);
}
