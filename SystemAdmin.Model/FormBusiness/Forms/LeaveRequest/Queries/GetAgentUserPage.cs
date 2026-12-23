using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Queries
{
    /// <summary>
    /// 查询请假单代理人选择视图请求参数
    /// </summary>
    public class GetAgentUserPage : PageModel
    {
        /// <summary>
        /// 表单Id
        /// </summary>
        public string FormId { get; set; } = string.Empty;

        /// <summary>
        /// 请假开始时间
        /// </summary>
        public DateTime? StartTime { get; set; }

        /// <summary>
        /// 请假结束时间
        /// </summary>
        public DateTime? EndTime { get; set; }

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
