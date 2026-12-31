namespace SystemAdmin.Model.FormBusiness.CompreQuery.Dto
{
    /// <summary>
    /// 综合统计报表结果
    /// </summary>
    public class StatisticsReportDto
    {
        /// <summary>
        /// 汇总
        /// </summary>
        public StatisticsSummaryDto Summary { get; set; } = new();

        /// <summary>
        /// 明细
        /// </summary>
        public List<StatisticsItemDto> Items { get; set; } = new();
    }
}
