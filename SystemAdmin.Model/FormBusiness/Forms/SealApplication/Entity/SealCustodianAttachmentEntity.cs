using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.Forms.SealApplication.Entity
{
    /// <summary>
    /// 用印申请单保管人用印单附件实体
    /// </summary>
    [SugarTable("[Forms].[SealCustodianAttachment]")]
    public class SealCustodianAttachmentEntity
    {
        /// <summary>
        /// 附件Id
        /// </summary>
        public long AttachmentId { get; set; }

        /// <summary>
        /// 表单Id
        /// </summary>
        public long FormId { get; set; }

        /// <summary>
        /// 附件文件名
        /// </summary>
        public string AttachmentName { get; set; } = string.Empty;

        /// <summary>
        /// 附件文件相对路径
        /// </summary>
        public string AttachmentPath { get; set; } = string.Empty;

        /// <summary>
        /// 附件文件大小（kb）
        /// </summary>
        public int AttachmentSize { get; set; }

        /// <summary>
        /// 创建人
        /// </summary>
        public long CreatedBy { get; set; }

        /// <summary>
        /// 创建时间
        /// </summary>
        public DateTime CreatedDate { get; set; }
    }
}
