namespace SystemAdmin.Model.FormBusiness.Forms.SealApplication.Dto
{
    /// <summary>
    /// 用印申请单下拉选项Dto
    /// </summary>
    public class SealDropDto
    {
        /// <summary>
        /// 申请用印法人下拉（数据字典 SealCompany）
        /// </summary>
        public List<SealOptionDto> CompanyList { get; set; } = new List<SealOptionDto>();

        /// <summary>
        /// 币别下拉（数据字典 Currency）
        /// </summary>
        public List<SealOptionDto> CurrencyList { get; set; } = new List<SealOptionDto>();
    }

    /// <summary>
    /// 用印申请单下拉选项项
    /// </summary>
    public class SealOptionDto
    {
        /// <summary>
        /// 编码
        /// </summary>
        public string Code { get; set; } = string.Empty;

        /// <summary>
        /// 名称
        /// </summary>
        public string Name { get; set; } = string.Empty;
    }
}
