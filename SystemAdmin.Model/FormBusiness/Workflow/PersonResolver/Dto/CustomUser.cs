namespace SystemAdmin.Model.FormBusiness.Workflow.PersonResolver.Dto
{
    /// <summary>
    /// 自定义审批人结果，支持部门职级或点名人员
    /// </summary>
    public class CustomUser
    {
        /// <summary>
        /// 部门Id
        /// </summary>
        public long DepartmentId { get; set; }

        /// <summary>
        /// 部门等级Id
        /// </summary>
        public long DepartmentLevelId { get; set; }

        /// <summary>
        /// 职级Id
        /// </summary>
        public long PositionId { get; set; }

        /// <summary>
        /// 点名人员Id（按顺序）；非空时忽略部门职级
        /// </summary>
        public List<long> UserIds { get; set; } = new List<long>();
    }
}
