namespace SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Dto
{
    /// <summary>
    /// 请假单时间冲突Dto
    /// </summary>
    public class LeaveTimeConflictDto
    {
        /// <summary>
        /// 申请人Id
        /// </summary>
        public long ApplicantUserId { get; set; }

        /// <summary>
        /// 请假单代理人Id（可能尚未选择代理人）
        /// </summary>
        public long? AgentUserId { get; set; }

        /// <summary>
        /// 开始时间
        /// </summary>
        public DateTime StartTime { get; set; }

        /// <summary>
        /// 结束时间
        /// </summary>
        public DateTime EndTime { get; set; }
    }
}
