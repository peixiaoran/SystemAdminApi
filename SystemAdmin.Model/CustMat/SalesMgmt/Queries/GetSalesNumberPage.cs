using SqlSugar;

namespace SystemAdmin.Model.CustMat.SalesMgmt.Queries
{
    /// <summary>
    /// 业务负责料号分页查询条件
    /// </summary>
    public class GetSalesNumberPage : PageModel
    {
        /// <summary>
        /// 料号编码
        /// </summary>
        public string PartNumber { get; set; } = string.Empty;
    }
}
