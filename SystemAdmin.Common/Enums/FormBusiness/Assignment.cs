namespace SystemAdmin.Common.Enums.FormBusiness
{
    /// <summary>
    /// 步骤指派规则枚举
    /// </summary>
    public enum Assignment
    {
        /// <summary>
        /// 组织架构
        /// </summary>
        Org = 1,

        /// <summary>
        /// 指定部门用户级别
        /// </summary>
        DeptUser = 2,

        /// <summary>
        /// 指定用户
        /// </summary>
        AssignedUser = 3,

        /// <summary>
        /// 自定义规则
        /// </summary>
        Custom = 4,

        /// <summary>
        /// 加审
        /// </summary>
        AddReview = 5,

        /// <summary>
        /// 组织架构 &amp; 职能
        /// </summary>
        OrgFunction = 6,
    }
}
