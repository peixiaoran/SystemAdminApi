using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Queries
{
    /// <summary>
    /// 交接影响范围查询参数
    /// </summary>
    public class WorkflowHandoverQuery : PageModel
    {
        /// <summary>
        /// 原审批人员Id
        /// </summary>
        public string SourceUserId { get; set; } = string.Empty;

        /// <summary>
        /// 交接类型（Pending 当前待审、Assigned 指定人员）
        /// </summary>
        public string Kind { get; set; } = string.Empty;
    }

    /// <summary>
    /// 交接人员分页查询参数
    /// </summary>
    public class WorkflowHandoverUserQuery : PageModel
    {
        /// <summary>
        /// 用户工号
        /// </summary>
        public string UserNo { get; set; } = string.Empty;

        /// <summary>
        /// 用户姓名
        /// </summary>
        public string UserName { get; set; } = string.Empty;

        /// <summary>
        /// 是否仅查询在职、未冻结人员
        /// </summary>
        public bool OnlyAvailable { get; set; }

        /// <summary>
        /// 排除的用户Id
        /// </summary>
        public string? ExcludeUserId { get; set; }
    }
}
