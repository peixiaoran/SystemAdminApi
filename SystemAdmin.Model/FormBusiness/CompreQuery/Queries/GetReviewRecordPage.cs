using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.CompreQuery.Queries
{
    /// <summary>
    /// 审批记录查询分页条件
    /// </summary>
    public class GetReviewRecordPage : PageModel
    {
        /// <summary>
        /// 表单组别Id
        /// </summary>
        public string FormGroupId { get; set; } = string.Empty;

        /// <summary>
        /// 表单类别Id
        /// </summary>
        public string FormTypeId { get; set; } = string.Empty;

        /// <summary>
        /// 表单单号
        /// </summary>
        public string FormNo { get; set; } = string.Empty;

        /// <summary>
        /// 审批结果
        /// </summary>
        public string ReviewResult { get; set; } = string.Empty;

        /// <summary>
        /// 审批类型
        /// </summary>
        public string ReviewType { get; set; } = string.Empty;

        /// <summary>
        /// 关键字
        /// </summary>
        public string Keyword { get; set; } = string.Empty;

        /// <summary>
        /// 审批开始时间
        /// </summary>
        public DateTime? StartDate { get; set; }

        /// <summary>
        /// 审批结束时间
        /// </summary>
        public DateTime? EndDate { get; set; }
    }
}
