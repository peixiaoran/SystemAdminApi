using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.CustMat.SalesMgmt.Dto
{
    /// <summary>
    /// 料号分配信息Dto
    /// </summary>
    public class NumberAssignDto
    {
        /// <summary>
        /// 公司料号（主键）
        /// </summary>
        public string PartNumber { get; set; } = string.Empty;

        /// <summary>
        /// 品名
        /// </summary>
        public string PartName { get; set; } = string.Empty;

        /// <summary>
        /// 业务负责人Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long SalesUserId { get; set; }

        /// <summary>
        /// 业务负责人工号
        /// </summary>
        public string UserNo { get; set; } = string.Empty;

        /// <summary>
        /// 业务负责人姓名
        /// </summary>
        public string UserName { get; set; } = string.Empty;

        /// <summary>
        /// 关联客户编码，多个以顿号连接，无对照时为空
        /// </summary>
        public string CustomerCode { get; set; } = string.Empty;
    }
}
