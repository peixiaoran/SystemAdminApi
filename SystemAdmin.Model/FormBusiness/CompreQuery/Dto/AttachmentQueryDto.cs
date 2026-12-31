using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.FormBusiness.CompreQuery.Dto
{
    /// <summary>
    /// 附件查询结果
    /// </summary>
    public class AttachmentQueryDto
    {
        /// <summary>
        /// 附件Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long AttachmentId { get; set; }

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
        /// 附件名称
        /// </summary>
        public string AttachmentName { get; set; } = string.Empty;

        /// <summary>
        /// 附件路径
        /// </summary>
        public string AttachmentPath { get; set; } = string.Empty;

        /// <summary>
        /// 附件大小（KB）
        /// </summary>
        public int AttachmentSize { get; set; }

        /// <summary>
        /// 上传人
        /// </summary>
        public string UploadUserName { get; set; } = string.Empty;

        /// <summary>
        /// 申请人
        /// </summary>
        public string ApplyUserName { get; set; } = string.Empty;

        /// <summary>
        /// 申请人部门
        /// </summary>
        public string ApplyUserDeptName { get; set; } = string.Empty;

        /// <summary>
        /// 上传时间
        /// </summary>
        public DateTime CreatedDate { get; set; }
    }
}
