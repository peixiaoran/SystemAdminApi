using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.FormBusiness.CompreQuery.Dto
{
    /// <summary>
    /// 审批交接记录查询结果
    /// </summary>
    public class HandoverRecordQueryDto
    {
        /// <summary>
        /// 交接记录Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long HandoverRecordId { get; set; }

        /// <summary>
        /// 交接类型
        /// </summary>
        public string Kind { get; set; } = string.Empty;

        /// <summary>
        /// 交接类型名称
        /// </summary>
        public string KindName { get; set; } = string.Empty;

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
        /// 操作人员工号
        /// </summary>
        public string OperationUserNo { get; set; } = string.Empty;

        /// <summary>
        /// 操作人员姓名
        /// </summary>
        public string OperationUserName { get; set; } = string.Empty;

        /// <summary>
        /// 表单Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long FormId { get; set; }

        /// <summary>
        /// 表单单号
        /// </summary>
        public string FormNo { get; set; } = string.Empty;

        /// <summary>
        /// 表单类型
        /// </summary>
        public string FormTypeName { get; set; } = string.Empty;

        /// <summary>
        /// 步骤名称
        /// </summary>
        public string StepName { get; set; } = string.Empty;

        /// <summary>
        /// 审批方式
        /// </summary>
        public string ReviewMode { get; set; } = string.Empty;

        /// <summary>
        /// 审批方式名称
        /// </summary>
        public string ReviewModeName { get; set; } = string.Empty;

        /// <summary>
        /// 申请人
        /// </summary>
        public string ApplyUserName { get; set; } = string.Empty;

        /// <summary>
        /// 申请人部门
        /// </summary>
        public string ApplyUserDeptName { get; set; } = string.Empty;

        /// <summary>
        /// 交接时间
        /// </summary>
        public DateTime HandoverDate { get; set; }
    }
}
