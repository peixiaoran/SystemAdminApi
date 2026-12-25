using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.Forms.SealApplication.Entity
{
    /// <summary>
    /// 用印单位保管人配置实体
    /// </summary>
    [SugarTable("[LegalAffairs].[SealCustodian]")]
    public class SealCustodianEntity
    {
        /// <summary>
        /// 保管人配置Id
        /// </summary>
        public long CustodianId { get; set; }

        /// <summary>
        /// 用印单位代码
        /// </summary>
        public string SealCompany { get; set; } = string.Empty;

        /// <summary>
        /// 用印单位名称
        /// </summary>
        public string SealCompanyName { get; set; } = string.Empty;

        /// <summary>
        /// 保管人用户Id
        /// </summary>
        public long UserId { get; set; }

        /// <summary>
        /// 创建人
        /// </summary>
        public long CreatedBy { get; set; }

        /// <summary>
        /// 创建日期
        /// </summary>
        public DateTime CreatedDate { get; set; }

        /// <summary>
        /// 修改人
        /// </summary>
        public long? ModifiedBy { get; set; }

        /// <summary>
        /// 修改日期
        /// </summary>
        public DateTime? ModifiedDate { get; set; }
    }
}
