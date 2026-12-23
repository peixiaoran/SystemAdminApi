namespace SystemAdmin.Model.FormBusiness.FormWorkflow.Commands
{
    /// <summary>
    /// 步骤指定用户新增/修改类
    /// </summary>
    public class WorkflowStepUserUpsert
    {
        /// <summary>
        /// 指定用户Id集合（单审一人，或审/会审可多人）
        /// </summary>
        public List<string> UserIds { get; set; } = new List<string>();
    }
}
