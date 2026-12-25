namespace SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Commands
{
    /// <summary>
    /// 工作交接提交参数
    /// </summary>
    public class WorkHandoverUpsert
    {
        /// <summary>
        /// 被交接用户Id
        /// </summary>
        public string SourceUserId { get; set; } = string.Empty;

        /// <summary>
        /// 交接用户Id
        /// </summary>
        public string TargetUserId { get; set; } = string.Empty;

        /// <summary>
        /// 选中的代理或兼任关系标识
        /// </summary>
        public List<string> SelectedKeys { get; set; } = new List<string>();
    }
}
