using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.Forms.ContractReview.Entity
{
    /// <summary>
    /// 合同评审表
    /// </summary>
    [SugarTable("[Forms].[ContractReview]")]
    public class ContractReviewEntity
    {
        [SugarColumn(IsPrimaryKey = true)]
        public long FormId { get; set; }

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
        /// 创建人
        /// </summary>
        public long CreatedBy { get; set; }

        /// <summary>
        /// 创建时间
        /// </summary>
        public DateTime CreatedDate { get; set; }

        /// <summary>
        /// 修改人
        /// </summary>
        public long? ModifiedBy { get; set; }

        /// <summary>
        /// 修改时间
        /// </summary>
        public DateTime? ModifiedDate { get; set; }
    }
}
