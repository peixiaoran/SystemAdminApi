using SqlSugar;

namespace SystemAdmin.Model.CustMat.SalesMgmt.Queries
{
    /// <summary>
    /// 料号分配分页查询条件
    /// </summary>
    public class GetNumberAssignPage : PageModel
    {
        /// <summary>
        /// 公司料号
        /// </summary>
        public string PartNumber { get; set; } = string.Empty;

        /// <summary>
        /// 业务负责人Id
        /// </summary>
        public string SalesUserId { get; set; } = string.Empty;

        /// <summary>
        /// 业务负责人姓名
        /// </summary>
        public string UserName { get; set; } = string.Empty;
    }
}
