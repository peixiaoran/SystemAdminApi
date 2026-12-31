namespace SystemAdmin.Model.FormBusiness.CompreQuery.Dto
{
    /// <summary>
    /// 综合统计汇总
    /// </summary>
    public class StatisticsSummaryDto
    {
        /// <summary>
        /// 合计
        /// </summary>
        public int TotalCount { get; set; }

        /// <summary>
        /// 待送审
        /// </summary>
        public int PendingSubmitCount { get; set; }

        /// <summary>
        /// 审批中
        /// </summary>
        public int UnderReviewCount { get; set; }

        /// <summary>
        /// 已驳回
        /// </summary>
        public int RejectedCount { get; set; }

        /// <summary>
        /// 已批准
        /// </summary>
        public int ApprovedCount { get; set; }

        /// <summary>
        /// 已作废
        /// </summary>
        public int VoidedCount { get; set; }
    }
}
