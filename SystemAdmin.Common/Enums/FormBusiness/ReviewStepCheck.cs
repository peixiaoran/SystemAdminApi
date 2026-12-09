namespace SystemAdmin.Common.Enums.FormBusiness
{
    /// <summary>
    /// 签核 / 驳回前，页面所在步骤的判定结果（识别多页面重复操作）
    /// </summary>
    public enum ReviewStepCheck
    {
        /// <summary>
        /// 页面步骤即当前步骤且本人有待签，放行
        /// </summary>
        Pass = 0,

        /// <summary>
        /// 单据已撤回
        /// </summary>
        Withdrawn = 1,

        /// <summary>
        /// 页面步骤已处理，单据流转到的当前步骤仍需本人审批
        /// </summary>
        HandledNext = 2,

        /// <summary>
        /// 本人（含代理）已在本轮处理过页面步骤，属于重复操作
        /// </summary>
        AlreadyHandled = 3,

        /// <summary>
        /// 其他情况：无权审批
        /// </summary>
        NoPermission = 4,
    }
}
