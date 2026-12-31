using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.FormBusiness.CompreQuery.Dto
{
    /// <summary>
    /// 综合统计明细行
    /// </summary>
    public class StatisticsItemDto
    {
        /// <summary>
        /// 表单组别Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long FormGroupId { get; set; }

        /// <summary>
        /// 表单组别名称
        /// </summary>
        public string FormGroupName { get; set; } = string.Empty;

        /// <summary>
        /// 表单类别Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long FormTypeId { get; set; }

        /// <summary>
        /// 表单类型名称
        /// </summary>
        public string FormTypeName { get; set; } = string.Empty;

        /// <summary>
        /// 合计
        /// </summary>
        public int TotalCount { get; set; }

        /// <summary>
        /// 待送审
        /// </summary>
        public int PendingSubmitCount { get; set; }

        /// <summary>
        /// 审批中
        /// </summary>
        public int UnderReviewCount { get; set; }

        /// <summary>
        /// 已驳回
        /// </summary>
        public int RejectedCount { get; set; }

        /// <summary>
        /// 已批准
        /// </summary>
        public int ApprovedCount { get; set; }

        /// <summary>
        /// 已作废
        /// </summary>
        public int VoidedCount { get; set; }
    }
}
