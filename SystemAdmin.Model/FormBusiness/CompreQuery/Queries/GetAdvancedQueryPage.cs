using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.CompreQuery.Queries
{
    /// <summary>
    /// 高级组合查询分页条件
    /// </summary>
    public class GetAdvancedQueryPage : PageModel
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
        /// 表单状态
        /// </summary>
        public string FormStatus { get; set; } = string.Empty;

        /// <summary>
        /// 表单单号
        /// </summary>
        public string FormNo { get; set; } = string.Empty;

        /// <summary>
        /// 关键字
        /// </summary>
        public string Keyword { get; set; } = string.Empty;

        /// <summary>
        /// 申请开始时间
        /// </summary>
        public DateTime? StartDate { get; set; }

        /// <summary>
        /// 申请结束时间
        /// </summary>
        public DateTime? EndDate { get; set; }

        /// <summary>
        /// 组合条件
        /// </summary>
        public List<AdvancedQueryCondition> Conditions { get; set; } = new();
    }
}
