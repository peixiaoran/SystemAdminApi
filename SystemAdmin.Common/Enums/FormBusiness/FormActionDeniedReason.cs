namespace SystemAdmin.Common.Enums.FormBusiness
{
    /// <summary>
    /// 表单作废 / 撤回被拒绝的原因
    /// </summary>
    public enum FormActionDeniedReason
    {
        /// <summary>
        /// 允许操作
        /// </summary>
        None = 0,

        /// <summary>
        /// 单据不存在或已被删除
        /// </summary>
        NotFound = 1,

        /// <summary>
        /// 不是本人提交的单据
        /// </summary>
        NotApplicant = 2,

        /// <summary>
        /// 单据当前状态不允许该操作
        /// </summary>
        InvalidStatus = 3,

        /// <summary>
        /// 已驳回到开始步骤，不可撤回
        /// </summary>
        RejectedToStart = 4,
    }
}
