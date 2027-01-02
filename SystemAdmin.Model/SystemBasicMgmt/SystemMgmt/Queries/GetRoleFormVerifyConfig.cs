namespace SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Queries
{
    /// <summary>
    /// 查询角色表单核查权限配置请求参数
    /// </summary>
    public class GetRoleFormVerifyConfig
    {
        /// <summary>
        /// 角色Id
        /// </summary>
        public string RoleId { get; set; } = string.Empty;
    }
}
