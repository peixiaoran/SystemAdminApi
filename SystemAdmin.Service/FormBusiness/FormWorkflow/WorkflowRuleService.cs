using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Commands;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Dto;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Repository.FormBusiness.FormWorkflow;

namespace SystemAdmin.Service.FormBusiness.FormWorkflow
{
    public class WorkflowRuleService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<WorkflowRuleService> _logger;
        private readonly SqlSugarScope _db;
        private readonly WorkflowRuleRepository _workflowRuleRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "FormBusiness.FormWorkflow.WorkflowRule";

        public WorkflowRuleService(CurrentUser loginuser, ILogger<WorkflowRuleService> logger, SqlSugarScope db, WorkflowRuleRepository workflowRuleRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _workflowRuleRepo = workflowRuleRepo;
            _localization = localization;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            var drop = await _workflowRuleRepo.GetFormGroupDrop();
            return Result<List<FormGroupDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 表单类别下拉
        /// </summary>
        /// <param name="formGroupId"></param>
        /// <returns></returns>
        public async Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop(string formGroupId)
        {
            var drop = await _workflowRuleRepo.GetFormTypeDrop(long.Parse(formGroupId));
            return Result<List<FormTypeDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 职级下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<PositionDropDto>>> GetPositionDrop()
        {
            var drop = await _workflowRuleRepo.GetPositionDrop();
            return Result<List<PositionDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 新增规则
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertWorkflowRule(WorkflowRuleUpsert upsert)
        {
            // 规则是否重复配置
            var isRepat = await _workflowRuleRepo.RuleIsRepeat(long.Parse(upsert.FormTypeId), long.TryParse(upsert.PositionId, out var positionId) ? positionId : null, upsert.Guidance);
            if (isRepat)
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}Repat"));
            }
            else
            {
                var entity = new WorkflowRuleEntity()
                {
                    RuleId = SnowFlakeSingle.Instance.NextId(),
                    FormTypeId = long.Parse(upsert.FormTypeId),
                    RuleNameCn = upsert.RuleNameCn,
                    RuleNameEn = upsert.RuleNameEn,
                    PositionId = long.TryParse(upsert.PositionId, out var ipositionId) ? ipositionId : null,
                    Guidance = upsert.Guidance,
                    Version = upsert.Version,
                    EffectiveStartDate = upsert.EffectiveStartDate,
                    EffectiveEndDate = upsert.EffectiveEndDate,
                    SortOrder = upsert.SortOrder,
                    CreatedBy = _loginuser.UserId,
                    CreatedDate = DateTime.Now,
                };

                var txResult = await _db.ExecuteInTranAsync(async () =>
                {
                    var count = await _workflowRuleRepo.InsertWorkflowRule(entity);
                    return new { count };
                });
                var count = txResult.count;

                return count >= 1
                        ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"))
                        : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));
            }
        }

        /// <summary>
        /// 删除规则
        /// </summary>
        /// <param name="ruleId"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteWorkflowRule(string ruleId)
        {
            var isExistStep = await _workflowRuleRepo.GetWorkflowRuleStepIsExist(long.Parse(ruleId));
            if (isExistStep)
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}Exist"));
            }
            else
            {
                var txResult = await _db.ExecuteInTranAsync(async () =>
                {
                    var count = await _workflowRuleRepo.DeleteWorkflowRule(long.Parse(ruleId));
                    return new { count };
                });
                var count = txResult.count;

                return count >= 1
                        ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                        : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
            }
        }

        /// <summary>
        /// 修改规则
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateWorkflowRule(WorkflowRuleUpsert upsert)
        {
            var entity = new WorkflowRuleEntity()
            {
                RuleId = long.Parse(upsert.RuleId),
                FormTypeId = long.Parse(upsert.FormTypeId),
                RuleNameCn = upsert.RuleNameCn,
                RuleNameEn = upsert.RuleNameEn,
                PositionId = long.TryParse(upsert.PositionId, out var positionId) ? positionId : null,
                Guidance = upsert.Guidance,
                Version = upsert.Version,
                EffectiveStartDate = upsert.EffectiveStartDate,
                EffectiveEndDate = upsert.EffectiveEndDate,
                SortOrder = upsert.SortOrder,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now,
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                var count = await _workflowRuleRepo.UpdateWorkflowRule(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));
        }

        /// <summary>
        /// 查询规则实体
        /// </summary>
        /// <param name="ruleId"></param>
        /// <returns></returns>
        public async Task<Result<WorkflowRuleDto>> GetWorkflowRuleEntity(string ruleId)
        {
            var entity = await _workflowRuleRepo.GetWorkflowRuleEntity(long.Parse(ruleId));
            return Result<WorkflowRuleDto>.Ok(entity);
        }

        /// <summary>
        /// 查询规则分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<WorkflowRuleDto>> GetWorkflowRulePage(GetWorkflowRulePage getPage)
        {
            return await _workflowRuleRepo.GetWorkflowRulePage(getPage);
        }
    }
}
