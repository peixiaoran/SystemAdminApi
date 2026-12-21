namespace SystemAdmin.Model.FormBusiness.FormOperate.Dto
{
    public class VoidedFormExcelDto
    {
        public string FormTypeName { get; set; } = string.Empty;
        public string FormNo { get; set; } = string.Empty;
        public DateOnly ApplicantDate { get; set; }
        public string FormStatusName { get; set; } = string.Empty;
        public DateTime VoidedDate { get; set; }
        public string ApplyUserName { get; set; } = string.Empty;
        public string ApplyUserDeptName { get; set; } = string.Empty;
    }
}
