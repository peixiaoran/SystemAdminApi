namespace SystemAdmin.Model.FormBusiness.CompreQuery.Queries
{
    /// <summary>
    /// 高级组合查询条件
    /// </summary>
    public class AdvancedQueryCondition
    {
        /// <summary>
        /// 字段（FormNo、Applicant、Department、FormContent、Attachment、AddReviewer）
        /// </summary>
        public string Field { get; set; } = string.Empty;

        /// <summary>
        /// 操作符（contains、equals）
        /// </summary>
        public string Operator { get; set; } = string.Empty;

        /// <summary>
        /// 条件值
        /// </summary>
        public string Value { get; set; } = string.Empty;
    }
}
