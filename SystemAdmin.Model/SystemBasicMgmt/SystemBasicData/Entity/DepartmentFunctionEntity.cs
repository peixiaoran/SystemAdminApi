using SqlSugar;

namespace SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity
{
    /// <summary>
    /// 部门职能关联实体类
    /// </summary>
    [SugarTable("[Basic].[DepartmentFunction]")]
    public class DepartmentFunctionEntity
    {
        /// <summary>
        /// 部门Id
        /// </summary>
        [SugarColumn(IsPrimaryKey = true)]
        public long DepartmentId { get; set; }

        /// <summary>
        /// 职能编码
        /// </summary>
        [SugarColumn(IsPrimaryKey = true, Length = 30)]
        public string FunctionCode { get; set; } = string.Empty;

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
