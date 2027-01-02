using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto
{
    /// <summary>
    /// 角色表单核查权限-表单组别Dto
    /// </summary>
    public class RoleFormVerifyGroupDto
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
        /// 组别下的表单类别集合
        /// </summary>
        public List<RoleFormVerifyTypeDto> FormTypeChildren { get; set; } = new List<RoleFormVerifyTypeDto>();
    }
}
