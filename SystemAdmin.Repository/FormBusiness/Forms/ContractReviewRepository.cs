using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.Forms.ContractReview.Dto;
using SystemAdmin.Model.FormBusiness.Forms.ContractReview.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Repository.FormBusiness.Forms
{
    /// <summary>
    /// 合同评审表数据访问
    /// </summary>
    public class ContractReviewRepository(SqlSugarScope db, Language lang, FormManager manager)
    {
        public Task<bool> IsContractType(long typeId)
            => db.Queryable<FormTypeEntity>().AnyAsync(t => t.FormTypeId == typeId && t.Prefix == "CRF");

        public Task<int> InitContractReview(ContractReviewEntity entity)
            => db.Insertable(entity).ExecuteCommandAsync();

        public Task<ContractReviewEntity> GetEntity(long formId)
            => db.Queryable<ContractReviewEntity>().Where(x => x.FormId == formId).FirstAsync();

        /// <summary>
        /// 为流程配置前创建的待送审草稿补上起始步骤
        /// </summary>
        public async Task BindDraftStartStep(long formId)
        {
            var pending = FormStatus.PendingSubmit.ToEnumString();
            var stepId = await db.Queryable<FormInstanceEntity>()
                                 .InnerJoin<WorkflowStepEntity>((f, s) => f.FormTypeId == s.FormTypeId)
                                 .Where((f, s) => f.FormId == formId && f.FormStatus == pending
                                               && f.CurrentStepId == null && s.IsStartStep == 1)
                                 .Select((f, s) => (long?)s.StepId)
                                 .FirstAsync();
            if (!stepId.HasValue) return;

            await db.Updateable<FormInstanceEntity>()
                    .SetColumns(f => new FormInstanceEntity { CurrentStepId = stepId })
                    .Where(f => f.FormId == formId && f.CurrentStepId == null && f.FormStatus == pending)
                    .ExecuteCommandAsync();
            await db.Updateable<PendingReviewEntity>()
                    .SetColumns(p => new PendingReviewEntity { StepId = stepId })
                    .Where(p => p.FormId == formId && p.StepId == null)
                    .ExecuteCommandAsync();
        }

        public Task<bool> IsAddReviewStep(long? stepId)
        {
            if (stepId == null) return Task.FromResult(false);
            var assignment = Assignment.AddReview.ToEnumString();
            return db.Queryable<WorkflowStepEntity>().AnyAsync(s => s.StepId == stepId && s.Assignment == assignment);
        }

        public Task<List<ContractSiteDto>> GetSites()
        {
            return db.Queryable<DictionaryInfoEntity>()
                     .Where(d => d.DicType == "Sites")
                     .OrderBy(d => d.SortOrder)
                     .Select(d => new ContractSiteDto
                     {
                         Code = d.DicCode,
                         Name = lang.Locale == "zh-CN" ? d.DicNameCn : d.DicNameEn
                     }).ToListAsync();
        }

        public Task<ContractReviewDto> GetContractReview(long formId)
        {
            return db.Queryable<FormInstanceEntity>()
                     .InnerJoin<ContractReviewEntity>((f, c) => f.FormId == c.FormId)
                     .InnerJoin<UserInfoEntity>((f, c, u) => f.ApplicantUserId == u.UserId)
                     .InnerJoin<DepartmentInfoEntity>((f, c, u, d) => u.DepartmentId == d.DepartmentId)
                     .Where((f, c, u, d) => f.FormId == formId)
                     .Select((f, c, u, d) => new ContractReviewDto
                     {
                         FormId = f.FormId,
                         FormTypeId = f.FormTypeId,
                         CurrentStepId = f.CurrentStepId,
                         RuleId = f.RuleId,
                         FormNo = f.FormNo,
                         FormStatus = f.FormStatus,
                         ApplicantUserNo = u.UserNo,
                         ApplicantUserName = lang.Locale == "zh-CN" ? u.UserNameCn : u.UserNameEn,
                         ApplicantDeptName = lang.Locale == "zh-CN" ? d.DepartmentNameCn : d.DepartmentNameEn,
                         ApplicantDate = f.ApplicantDate,
                         ProductionSite = c.ProductionSite,
                         ContractName = c.ContractName,
                         OrderNo = c.OrderNo,
                         CustomerName = c.CustomerName,
                         ProjectName = c.ProjectName,
                         Specification = c.Specification,
                         DeliveryQuantity = c.DeliveryQuantity,
                         DeliveryDate = c.DeliveryDate,
                         Requirements = c.Requirements,
                     }).FirstAsync();
        }

        /// <summary>
        /// 按用户主档取得加审人及其实际部门
        /// </summary>
        public Task<List<FormAddReviewEntity>> GetReviewers(List<long> ids)
        {
            return db.Queryable<UserInfoEntity>()
                     .InnerJoin<DepartmentInfoEntity>((u, d) => u.DepartmentId == d.DepartmentId)
                     .Where((u, d) => ids.Contains(u.UserId) && u.IsEmployed == 1 && u.IsFreeze == 0)
                     .Select((u, d) => new FormAddReviewEntity
                     {
                         UserId = u.UserId,
                         UserNo = u.UserNo,
                         UserName = lang.Locale == "zh-CN" ? u.UserNameCn : u.UserNameEn,
                         DeptName = lang.Locale == "zh-CN" ? d.DepartmentNameCn : d.DepartmentNameEn
                     }).ToListAsync();
        }

        public async Task<int> SaveContractReview(ContractReviewEntity entity)
        {
            var count = await db.Updateable(entity)
                                .IgnoreColumns(x => new { x.CreatedBy, x.CreatedDate })
                                .ExecuteCommandAsync();
            await manager.SaveFormSearch(entity.FormId,
                [entity.ContractName, entity.OrderNo, entity.CustomerName, entity.ProjectName,
                 entity.Specification, entity.DeliveryQuantity?.ToString(), entity.DeliveryDate?.ToString("yyyy-MM-dd"),
                 entity.Requirements], [("Sites", entity.ProductionSite)]);
            return count;
        }
    }
}
