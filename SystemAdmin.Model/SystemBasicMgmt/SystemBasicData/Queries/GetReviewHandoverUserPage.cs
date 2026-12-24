namespace SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries
{
    /// <summary>
    /// 离职交接人员查询参数
    /// </summary>
    public class GetReviewHandoverUserPage : GetUserInfoPage
    {
        /// <summary>
        /// 离职用户Id，选择列表排除此人
        /// </summary>
        public string UserId { get; set; } = string.Empty;

        /// <summary>
        /// 是否交接代理关系
        /// </summary>
        public bool HandoverAgent { get; set; }
    }
}
