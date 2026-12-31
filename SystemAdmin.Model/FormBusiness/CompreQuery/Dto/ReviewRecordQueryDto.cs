using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.FormBusiness.CompreQuery.Dto
{
    /// <summary>
    /// 审批记录查询结果
    /// </summary>
    public class ReviewRecordQueryDto
    {
        /// <summary>
        /// 表单Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long FormId { get; set; }

        /// <summary>
        /// 表单类别Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long FormTypeId { get; set; }

        /// <summary>
        /// 表单类型
        /// </summary>
        public string FormTypeName { get; set; } = string.Empty;

        /// <summary>
        /// 表单单号
        /// </summary>
        public string FormNo { get; set; } = string.Empty;

        /// <summary>
        /// 表单视图路径
        /// </summary>
        public string ViewPath { get; set; } = string.Empty;

        /// <summary>
        /// 步骤Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long StepId { get; set; }

        /// <summary>
        /// 步骤名称
        /// </summary>
        public string StepName { get; set; } = string.Empty;

        /// <summary>
        /// 审批类型
        /// </summary>
        public string ReviewType { get; set; } = string.Empty;

        /// <summary>
        /// 审批类型名称
        /// </summary>
        public string ReviewTypeName { get; set; } = string.Empty;

        /// <summary>
        /// 审批身份
        /// </summary>
        public string AppointmentType { get; set; } = string.Empty;

        /// <summary>
        /// 审批身份名称
        /// </summary>
        public string AppointmentTypeName { get; set; } = string.Empty;

        /// <summary>
        /// 审批结果
        /// </summary>
        public string ReviewResult { get; set; } = string.Empty;

        /// <summary>
        /// 审批结果名称
        /// </summary>
        public string ReviewResultName { get; set; } = string.Empty;

        /// <summary>
        /// 原审批人
        /// </summary>
        public string OriginalUserName { get; set; } = string.Empty;

        /// <summary>
        /// 实际审批人
        /// </summary>
        public string OperationUserName { get; set; } = string.Empty;

        /// <summary>
        /// 审批时间
        /// </summary>
        public DateTime ReviewDateTime { get; set; }

        /// <summary>
        /// 审批意见
        /// </summary>
        public string Comment { get; set; } = string.Empty;
    }
}
