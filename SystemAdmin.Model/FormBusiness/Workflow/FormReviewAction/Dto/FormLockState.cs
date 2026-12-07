namespace SystemAdmin.Model.FormBusiness.Workflow.FormReviewAction.Dto
{
    /// <summary>
    /// 加锁读取到的单据状态
    /// </summary>
    public class FormLockState
    {
        /// <summary>
        /// 申请人Id
        /// </summary>
        public long ApplicantUserId { get; set; }

        /// <summary>
        /// 单据状态
        /// </summary>
        public string FormStatus { get; set; } = string.Empty;

        /// <summary>
        /// 当前步骤Id
        /// </summary>
        public long? CurrentStepId { get; set; }
    }
}
