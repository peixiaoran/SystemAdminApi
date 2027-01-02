namespace SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Commands
{
    /// <summary>
    /// 角色表单核查权限更新类
    /// </summary>
    public class RoleFormVerifyUpsert
    {
        /// <summary>
        /// 角色Id
        /// </summary>
        public string RoleId { get; set; } = string.Empty;

        /// <summary>
        /// 选中表单类别Ids
        /// </summary>
        public List<string> SelectedFormTypeIds { get; set; } = new List<string>();
    }
}
