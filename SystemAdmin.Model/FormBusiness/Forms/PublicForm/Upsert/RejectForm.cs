namespace SystemAdmin.Model.FormBusiness.Forms.PublicForm.Upsert
{
    /// <summary>
    /// 驳回表单提交类
    /// </summary>
    public class RejectForm
    {
        /// <summary>
        /// 表单Id
        /// </summary>
        public string FormId { get; set; } = string.Empty;

        /// <summary>
        /// 页面打开时的当前步骤Id，用于识别多个页面重复驳回；不传则不做此判断
        /// </summary>
        public string? StepId { get; set; }

        /// <summary>
        /// 驳回至步骤Id
        /// </summary>
        public string RejectStepId { get; set; } = string.Empty;

        /// <summary>
        /// 审批意见
        /// </summary>
        public string? Comment { get; set; }
    }
}
