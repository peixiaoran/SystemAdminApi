using SqlSugar;

namespace SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries
{
    /// <summary>
    /// 查询工作交接人员分页参数
    /// </summary>
    public class GetWorkHandoverUserPage : PageModel
    {
        /// <summary>
        /// 被交接用户Id（排除不参与选择）
        /// </summary>
        public string SourceUserId { get; set; } = string.Empty;

        /// <summary>
        /// 用户工号
        /// </summary>
        public string UserNo { get; set; } = string.Empty;

        /// <summary>
        /// 用户姓名
        /// </summary>
        public string UserName { get; set; } = string.Empty;
    }
}
