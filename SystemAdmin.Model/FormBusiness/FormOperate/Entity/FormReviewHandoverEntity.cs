using SqlSugar;

namespace SystemAdmin.Model.FormBusiness.FormOperate.Entity
{
    /// <summary>
    /// 待审批任务交接记录
    /// </summary>
    [SugarTable("[Forms].[FormReviewHandover]")]
    public class FormReviewHandoverEntity
    {
        /// <summary>
        /// 交接记录Id
        /// </summary>
        [SugarColumn(IsPrimaryKey = true)]
        public long HandoverId { get; set; }

        /// <summary>
        /// 表单Id
        /// </summary>
        public long FormId { get; set; }

        /// <summary>
        /// 步骤Id
        /// </summary>
        public long StepId { get; set; }

        /// <summary>
        /// 原审批人员Id
        /// </summary>
        public long FromUserId { get; set; }

        /// <summary>
        /// 接手审批人员Id
        /// </summary>
        public long ToUserId { get; set; }

        /// <summary>
        /// 原审批身份
        /// </summary>
        public string FromAppointmentType { get; set; } = string.Empty;

        /// <summary>
        /// 操作人员Id
        /// </summary>
        public long OperationUserId { get; set; }

        /// <summary>
        /// 交接时间
        /// </summary>
        public DateTime HandoverDate { get; set; }
    }
}
