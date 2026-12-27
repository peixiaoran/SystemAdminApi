using SqlSugar;
using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto
{
    /// <summary>
    /// 角色菜单数据
    /// </summary>
    public class RoleMenuDto
    {
        /// <summary>
        /// 所属模块Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long ModuleId { get; set; }

        /// <summary>
        /// 菜单Id
        /// </summary>
        [SugarColumn(IsPrimaryKey = true)]
        [JsonConverter(typeof(LongToStringConverter))]
        public long MenuId { get; set; }

        /// <summary>
        /// 父级菜单Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long? ParentMenuId { get; set; }

        /// <summary>
        /// 菜单名称
        /// </summary>
        public string MenuName { get; set; } = string.Empty;

        /// <summary>
        /// 是否绑定
        /// </summary>
        public bool IsChecked { get; set; }

        /// <summary>
        /// 角色菜单子集合
        /// </summary>
        [SugarColumn(IsIgnore = true, IsTreeKey = true)]
        public List<RoleMenuDto> MenuChildren { get; set; } = new List<RoleMenuDto>();
    }
}
