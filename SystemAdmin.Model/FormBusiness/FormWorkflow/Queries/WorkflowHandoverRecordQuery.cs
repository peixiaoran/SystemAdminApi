using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Queries
{
    /// <summary>
    /// 交接记录查询参数
    /// </summary>
    public class WorkflowHandoverRecordQuery : PageModel
    {
        /// <summary>
        /// 原审批人员工号
        /// </summary>
        public string SourceUserNo { get; set; } = string.Empty;

        /// <summary>
        /// 接手审批人员工号
        /// </summary>
        public string TargetUserNo { get; set; } = string.Empty;
    }

    /// <summary>
    /// 交接记录明细查询参数
    /// </summary>
    public class WorkflowHandoverRecordDetailQuery : PageModel
    {
        /// <summary>
        /// 交接记录Id
        /// </summary>
        public string HandoverRecordId { get; set; } = string.Empty;
    }

    /// <summary>
    /// 用户代理和兼任关系查询参数
    /// </summary>
    public class WorkflowHandoverRelationQuery
    {
        /// <summary>
        /// 用户Id
        /// </summary>
        public string UserId { get; set; } = string.Empty;
    }
}
