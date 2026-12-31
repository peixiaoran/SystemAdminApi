namespace SystemAdmin.Model.FormBusiness.CompreQuery.Queries
{
    /// <summary>
    /// 综合统计报表查询条件
    /// </summary>
    public class GetStatisticsReportQuery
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
        /// 申请开始时间
        /// </summary>
        public DateTime? StartDate { get; set; }

        /// <summary>
        /// 申请结束时间
        /// </summary>
        public DateTime? EndDate { get; set; }
    }
}
