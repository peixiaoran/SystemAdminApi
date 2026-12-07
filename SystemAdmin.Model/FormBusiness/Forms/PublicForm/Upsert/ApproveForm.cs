namespace SystemAdmin.Model.FormBusiness.Forms.PublicForm.Upsert
{
    /// <summary>
    /// 审批表单提交类
    /// </summary>
    public class ApproveForm
    {
        /// <summary>
        /// 表单Id
        /// </summary>
        public string FormId { get; set; } = string.Empty;

        /// <summary>
        /// 页面打开时的当前步骤Id，用于识别多个页面重复签核；不传则不做此判断
        /// </summary>
        public string? StepId { get; set; }

        /// <summary>
        /// 审批意见
        /// </summary>
        public string? Comment { get; set; }
    }
}
