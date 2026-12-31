using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.CompreQuery.Queries
{
    /// <summary>
    /// 审批交接记录查询分页条件
    /// </summary>
    public class GetHandoverRecordQuery : PageModel
    {
        /// <summary>
        /// 原审批人（工号/姓名）
        /// </summary>
        public string SourceUserKeyword { get; set; } = string.Empty;

        /// <summary>
        /// 接手审批人（工号/姓名）
        /// </summary>
        public string TargetUserKeyword { get; set; } = string.Empty;

        /// <summary>
        /// 操作人（工号/姓名）
        /// </summary>
        public string OperationUserKeyword { get; set; } = string.Empty;

        /// <summary>
        /// 表单单号
        /// </summary>
        public string FormNo { get; set; } = string.Empty;

        /// <summary>
        /// 关键字
        /// </summary>
        public string Keyword { get; set; } = string.Empty;

        /// <summary>
        /// 交接开始时间
        /// </summary>
        public DateTime? StartDate { get; set; }

        /// <summary>
        /// 交接结束时间
        /// </summary>
        public DateTime? EndDate { get; set; }
    }
}
