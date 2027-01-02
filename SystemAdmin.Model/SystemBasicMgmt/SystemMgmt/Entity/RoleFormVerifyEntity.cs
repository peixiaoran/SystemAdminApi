using SqlSugar;

namespace SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Entity
{
    /// <summary>
    /// 角色表单核查权限实体
    /// </summary>
    [SugarTable("[Basic].[RoleFormVerify]")]
    public class RoleFormVerifyEntity
    {
        /// <summary>
        /// 角色Id
        /// </summary>
        public long RoleId { get; set; }

        /// <summary>
        /// 表单类别Id
        /// </summary>
        public long FormTypeId { get; set; }

        /// <summary>
        /// 创建人
        /// </summary>
        public long CreatedBy { get; set; }

        /// <summary>
        /// 创建时间
        /// </summary>
        public DateTime CreatedDate { get; set; }

        /// <summary>
        /// 修改人
        /// </summary>
        public long? ModifiedBy { get; set; }

        /// <summary>
        /// 修改时间
        /// </summary>
        public DateTime? ModifiedDate { get; set; }
    }
}
