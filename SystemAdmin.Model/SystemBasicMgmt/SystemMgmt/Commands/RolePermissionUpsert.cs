namespace SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Commands
{
    /// <summary>
    /// 角色模块菜单权限更新类
    /// </summary>
    public class RolePermissionUpsert
    {
        /// <summary>
        /// 角色Id
        /// </summary>
        public string RoleId { get; set; } = string.Empty;

        /// <summary>
        /// 选中模块Ids
        /// </summary>
        public List<string> SelectedModuleIds { get; set; } = new List<string>();

        /// <summary>
        /// 选中菜单Ids
        /// </summary>
        public List<string> SelectedMenuIds { get; set; } = new List<string>();
    }
}
