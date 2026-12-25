using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Dto
{
    /// <summary>
    /// 审批人员交接记录
    /// </summary>
    public class WorkflowHandoverRecordDto
    {
        /// <summary>
        /// 交接记录Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long HandoverRecordId { get; set; }

        /// <summary>
        /// 交接类型（Pending 当前待审）
        /// </summary>
        public string Kind { get; set; } = string.Empty;

        /// <summary>
        /// 原审批人员工号
        /// </summary>
        public string SourceUserNo { get; set; } = string.Empty;

        /// <summary>
        /// 原审批人员姓名
        /// </summary>
        public string SourceUserName { get; set; } = string.Empty;

        /// <summary>
        /// 接手审批人员工号
        /// </summary>
        public string TargetUserNo { get; set; } = string.Empty;

        /// <summary>
        /// 接手审批人员姓名
        /// </summary>
        public string TargetUserName { get; set; } = string.Empty;

        /// <summary>
        /// 影响数量
        /// </summary>
        public int AffectedCount { get; set; }

        /// <summary>
        /// 操作人员工号
        /// </summary>
        public string OperationUserNo { get; set; } = string.Empty;

        /// <summary>
        /// 操作人员姓名
        /// </summary>
        public string OperationUserName { get; set; } = string.Empty;

        /// <summary>
        /// 交接时间
        /// </summary>
        public DateTime HandoverDate { get; set; }
    }
}
