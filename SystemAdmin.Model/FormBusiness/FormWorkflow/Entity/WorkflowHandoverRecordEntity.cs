using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Entity
{
    /// <summary>
    /// 审批人员交接记录实体类
    /// </summary>
    [SugarTable("[Workflow].[WorkflowHandoverRecord]")]
    public class WorkflowHandoverRecordEntity
    {
        /// <summary>
        /// 交接记录Id
        /// </summary>
        [SugarColumn(IsPrimaryKey = true, ColumnDescription = "Primary Key")]
        public long HandoverRecordId { get; set; }

        /// <summary>
        /// 交接类型（Pending 当前待审）
        /// </summary>
        public string Kind { get; set; } = string.Empty;

        /// <summary>
        /// 原审批人员Id
        /// </summary>
        public long SourceUserId { get; set; }

        /// <summary>
        /// 接手审批人员Id
        /// </summary>
        public long TargetUserId { get; set; }

        /// <summary>
        /// 影响数量
        /// </summary>
        public int AffectedCount { get; set; }

        /// <summary>
        /// 操作人员Id
        /// </summary>
        public long OperationUserId { get; set; }

        /// <summary>
        /// 交接时间
        /// </summary>
        public DateTime HandoverDate { get; set; }
    }
}
