using SqlSugar;
using System.Text.Json.Serialization;
using SystemAdmin.Model.ModelHelper.ModelConverter;

namespace SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto
{
    /// <summary>
    /// 部门Dto
    /// </summary>
    public class DepartmentInfoDto
    {
        /// <summary>
        /// 部门主键Id
        /// </summary>
        [SugarColumn(IsPrimaryKey = true)]
        [JsonConverter(typeof(LongToStringConverter))]
        public long DepartmentId { get; set; }

        /// <summary>
        /// 部门编码（唯一标识）
        /// </summary>
        public string DepartmentCode { get; set; } = string.Empty;

        /// <summary>
        /// 部门名称（中文）
        /// </summary>
        public string DepartmentNameCn { get; set; } = string.Empty;

        /// <summary>
        /// 部门名称（英文）
        /// </summary>
        public string DepartmentNameEn { get; set; } = string.Empty;

        /// <summary>
        /// 上级部门Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long? ParentId { get; set; }

        /// <summary>
        /// 厂区
        /// </summary>
        public string Site { get; set; } = string.Empty;

        /// <summary>
        /// 部门级别Id
        /// </summary>
        [JsonConverter(typeof(LongToStringConverter))]
        public long DepartmentLevelId { get; set; }

        /// <summary>
        /// 部门职能编码
        /// </summary>
        [SugarColumn(IsIgnore = true)]
        public List<string> DepartmentFunctions { get; set; } = new();

        /// <summary>
        /// 部门职能名称
        /// </summary>
        public string? DepartmentFunctionsName { get; set; }

        /// <summary>
        /// 部门级别名称
        /// </summary>
        public string DepartmentLevelName { get; set; } = string.Empty;

        /// <summary>
        /// 部门描述
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// 排序值
        /// </summary>
        public int SortOrder { get; set; }

        /// <summary>
        /// 子节点集合
        /// </summary>
        [SugarColumn(IsIgnore = true, IsTreeKey = true)]
        public List<DepartmentInfoDto> DepartmentChildList { get; set; } = new List<DepartmentInfoDto>();
    }

    /// <summary>
    /// 部门详情Dto
    /// </summary>
    public class DepartmentInfoDetailDto : DepartmentInfoDto
    {
        /// <summary>
        /// 部门固定电话
        /// </summary>
        public string? Landline { get; set; }

        /// <summary>
        /// 部门邮箱
        /// </summary>
        public string? Email { get; set; }

        /// <summary>
        /// 部门地址
        /// </summary>
        public string? Address { get; set; }
    }
}
