using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Commands;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Dto;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Repository.FormBusiness.FormWorkflow;
using SystemAdmin.Repository.FormBusiness.Workflow;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;

namespace SystemAdmin.Service.FormBusiness.FormWorkflow
{
    public class WorkflowStepService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<WorkflowStepService> _logger;
        private readonly SqlSugarScope _db;
        private readonly WorkflowStepRepository _workflowStepRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "FormBusiness.FormWorkflow.WorkflowStep";
        private readonly string _stepFieldPer = "FormBusiness.FormWorkflow.StepFieldPer";

        public WorkflowStepService(CurrentUser loginuser, ILogger<WorkflowStepService> logger, SqlSugarScope db, WorkflowStepRepository workflowStepRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _workflowStepRepo = workflowStepRepo;
            _localization = localization;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            var drop = await _workflowStepRepo.GetFormGroupDrop();
            return Result<List<FormGroupDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 表单类别下拉
        /// </summary>
        /// <param name="formGroupId"></param>
        /// <returns></returns>
        public async Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop(string formGroupId)
        {
            var drop = await _workflowStepRepo.GetFormTypeDrop(long.Parse(formGroupId));
            return Result<List<FormTypeDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 步骤指派规则下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<AssignmentDropDto>>> GetAssignmentDrop()
        {
            var drop = await _workflowStepRepo.GetAssignmentDrop();
            return Result<List<AssignmentDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 步骤审批方式下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<ReviewModeDropDto>>> GetReviewModeDrop()
        {
            var drop = await _workflowStepRepo.GetReviewModeDrop();
            return Result<List<ReviewModeDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 部门级别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<DepartmentLevelDropDto>>> GetDepartmentLevelDrop()
        {
            var drop = await _workflowStepRepo.GetDepartmentLevelDrop();
            return Result<List<DepartmentLevelDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 职级下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<PositionDropDto>>> GetPositionDrop()
        {
            var drop = await _workflowStepRepo.GetPositionDrop();
            return Result<List<PositionDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 部门树下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
        {
            var drop = await _workflowStepRepo.GetDepartmentDrop();
            return Result<List<DepartmentDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 查询用户信息分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<UserInfoDto>> GetUserInfoPage(GetUserInfoPage getPage)
        {
            var page = await _workflowStepRepo.GetUserInfoPage(getPage);
            return page;
        }

        // 指定人员仅校验在职、未冻结，不要求 IsReview
        private async Task<string?> ValidateAssignedUsers(WorkflowStepUpsert upsert)
        {
            if (upsert.IsStartStep == 1 || !upsert.Assignment.MatchEnum(Assignment.AssignedUser))
                return null;

            var ids = upsert.stepUserUpsert?.UserIds;
            if (ids == null || ids.Count == 0 || ids.Any(id => !long.TryParse(id, out var value) || value <= 0))
                return "AssignedUsersRequired";

            var userIds = ids.Select(long.Parse).Distinct().ToList();
            if (upsert.ReviewMode != ReviewMode.Review.ToEnumString()
                && upsert.ReviewMode != ReviewMode.OrReview.ToEnumString()
                && upsert.ReviewMode != ReviewMode.AndReview.ToEnumString())
                return "AssignedReviewModeInvalid";
            if (upsert.ReviewMode == ReviewMode.Review.ToEnumString() && userIds.Count != 1)
                return "AssignedSingleUserOnly";

            var validCount = await _db.Queryable<UserInfoEntity>()
                                      .Where(user => userIds.Contains(user.UserId) && user.IsEmployed == 1 && user.IsFreeze == 0)
                                      .CountAsync();
            if (validCount != userIds.Count)
                return "AssignedUsersUnavailable";

            upsert.stepUserUpsert!.UserIds = userIds.Select(id => id.ToString()).ToList();
            return null;
        }

        private async Task<bool> IsValidOrgFunction(WorkflowStepUpsert upsert)
        {
            if (!Enum.TryParse<Assignment>(upsert.Assignment, true, out var assignment) || !Enum.IsDefined(assignment))
                return false;
            if (upsert.IsStartStep == 1 || assignment != Assignment.OrgFunction)
                return true;

            var config = upsert.stepOrgFunctionUpsert;
            return config != null
                && long.TryParse(config.DepartmentLevelId, out var levelId)
                && long.TryParse(config.PositionId, out var positionId)
                && !string.IsNullOrWhiteSpace(config.DepartmentFunctions)
                && await _db.Queryable<DictionaryInfoEntity>()
                    .AnyAsync(d => d.DicType == "Functions" && d.DicCode == config.DepartmentFunctions)
                && await _db.Queryable<DepartmentLevelEntity>().AnyAsync(d => d.DepartmentLevelId == levelId)
                && await _db.Queryable<PositionInfoEntity>().AnyAsync(p => p.PositionId == positionId);
        }

        private Task<int> InsertOrgFunction(long stepId, WorkflowStepOrgFunctionUpsert config)
        {
            return _workflowStepRepo.InsertWorkflowStepOrgFunction(new WorkflowStepOrgFunctionEntity
            {
                StepId = stepId,
                DepartmentLevelId = long.Parse(config.DepartmentLevelId),
                DepartmentFunctions = config.DepartmentFunctions,
                PositionId = long.Parse(config.PositionId),
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now
            });
        }

        /// <summary>
        /// 新增步骤
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertWorkflowStep(WorkflowStepUpsert upsert)
        {
            if (!await IsValidOrgFunction(upsert))
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}OrgFunctionInvalid"));

            var userValidation = await ValidateAssignedUsers(upsert);
            if (userValidation != null)
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}{userValidation}"));

            long stepId = SnowFlakeSingle.Instance.NextId();
            int insertOrgCount = 0;
            int insertDeptUserCount = 0;
            int insertUserCount = 0;
            int insertCustomCount = 0;
            int insertAddReviewCount = 0;

            // 加审顺序在表单类型内不可重复
            if (upsert.IsStartStep != 1
                && upsert.Assignment.MatchEnum(Assignment.AddReview)
                && await _workflowStepRepo.IsAddReviewSortOrderExist(long.Parse(upsert.FormTypeId), upsert.stepAddReviewUpsert.SortOrder))
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}AddReviewSortOrderExist"));
            }

            var stepEntity = new WorkflowStepEntity
            {
                StepId = stepId,
                FormTypeId = long.Parse(upsert.FormTypeId),
                StepNameCn = upsert.StepNameCn,
                StepNameEn = upsert.StepNameEn,
                IsStartStep = upsert.IsStartStep,
                Assignment = upsert.Assignment,
                ReviewMode = upsert.ReviewMode,
                IsReminderEnabled = upsert.IsReminderEnabled,
                ReminderIntervalMinutes = upsert.ReminderIntervalMinutes,
                SortOrder = upsert.SortOrder,
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now
            };

            var insertStepCount = await _db.ExecuteInTranAsync(async () =>
            {
                await ReviewTaskLock.AcquireAsync(_db, _localization);
                var stepCount = await _workflowStepRepo.InsertWorkflowStep(stepEntity);
                if (upsert.IsStartStep == 1)
                {
                    return stepCount;
                }

                // 根据不同的步骤指派规则，新增对应的步骤指派规则
                if (upsert.Assignment.MatchEnum(Assignment.Org))
                {
                    var orgEntity = new WorkflowStepOrgEntity()
                    {
                        StepId = stepId,
                        DeptLeaveId = long.Parse(upsert.stepOrgUpsert.DeptLeaveId),
                        PositionId = long.Parse(upsert.stepOrgUpsert.PositionId),
                        CreatedBy = _loginuser.UserId,
                        CreatedDate = DateTime.Now
                    };
                    insertOrgCount = await _workflowStepRepo.InsertWorkflowStepOrg(orgEntity);
                }
                else if (upsert.Assignment.MatchEnum(Assignment.OrgFunction))
                {
                    insertOrgCount = await InsertOrgFunction(stepId, upsert.stepOrgFunctionUpsert);
                }
                else if (upsert.Assignment.MatchEnum(Assignment.DeptUser))
                {
                    var stepDeptUserEntity = new WorkflowStepDeptUserEntity()
                    {
                        StepId = stepId,
                        DepartmentId = long.Parse(upsert.stepDeptUserUpsert.DepartmentId),
                        PositionId = long.Parse(upsert.stepDeptUserUpsert.PositionId),
                        CreatedBy = _loginuser.UserId,
                        CreatedDate = DateTime.Now
                    };
                    insertDeptUserCount = await _workflowStepRepo.InsertWorkflowStepDeptUser(stepDeptUserEntity);
                }
                else if (upsert.Assignment.MatchEnum(Assignment.AssignedUser))
                {
                    var userEntity = upsert.stepUserUpsert.UserIds.Select(userId => new WorkflowStepUserEntity
                    {
                        StepId = stepId,
                        UserId = long.Parse(userId),
                        CreatedBy = _loginuser.UserId,
                        CreatedDate = DateTime.Now
                    }).ToList();
                    insertUserCount = await _workflowStepRepo.InsertWorkflowStepUser(userEntity);
                }
                else if (upsert.Assignment.MatchEnum(Assignment.Custom))
                {
                    var customEntity = new WorkflowStepCustomEntity()
                    {
                        StepId = stepId,
                        Guidance = upsert.stepCustomUpsert.Guidance,
                        LogicalExplanation = upsert.stepCustomUpsert.LogicalExplanation,
                        CreatedBy = _loginuser.UserId,
                        CreatedDate = DateTime.Now
                    };
                    insertCustomCount = await _workflowStepRepo.InsertWorkflowStepCustom(customEntity);
                }
                else if (upsert.Assignment.MatchEnum(Assignment.AddReview))
                {
                    var addReviewEntity = new WorkflowStepAddReviewEntity()
                    {
                        StepId = stepId,
                        SortOrder = upsert.stepAddReviewUpsert.SortOrder,
                        CreatedBy = _loginuser.UserId,
                        CreatedDate = DateTime.Now
                    };
                    insertAddReviewCount = await _workflowStepRepo.InsertWorkflowStepAddReview(addReviewEntity);
                }
                return stepCount;
            });

            var success = insertStepCount >= 1
                && (upsert.IsStartStep == 1 || insertOrgCount >= 1 || insertDeptUserCount >= 1 || insertUserCount >= 1 || insertCustomCount >= 1 || insertAddReviewCount >= 1);
            return success
                    ? Result<int>.Ok(insertStepCount, _localization.ReturnMsg($"{_this}InsertSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));
        }

        /// <summary>
        /// 删除步骤
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteWorkflowStep(string stepId)
        {
            var isExist = await _workflowStepRepo.GetWorkflowRuleStepIsExist(long.Parse(stepId));
            if (isExist)
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}Exist"));
            }

            // 删除所有步骤的配置
            var (delStepCount, delOrgCount, delDeptUserCount, delUserCount, delCustomCount, delAddReviewCount, delFieldPermissionCount) =
                await _db.ExecuteInTranAsync(async () =>
                {
                    await ReviewTaskLock.AcquireAsync(_db, _localization);
                    var stepCount = await _workflowStepRepo.DeleteWorkflowStep(long.Parse(stepId));
                    var orgCount = await _workflowStepRepo.DeleteWorkflowStepOrg(long.Parse(stepId));
                    orgCount += await _workflowStepRepo.DeleteWorkflowStepOrgFunction(long.Parse(stepId));
                    var deptUserCount = await _workflowStepRepo.DeleteWorkflowStepDeptUser(long.Parse(stepId));
                    var userCount = await _workflowStepRepo.DeleteWorkflowStepUser(long.Parse(stepId));
                    var customCount = await _workflowStepRepo.DeleteWorkflowStepCustom(long.Parse(stepId));
                    var addReviewCount = await _workflowStepRepo.DeleteWorkflowStepAddReview(long.Parse(stepId));
                    var fieldPermissionCount = await _workflowStepRepo.DeleteStepFieldPermission(long.Parse(stepId));
                    return (stepCount, orgCount, deptUserCount, userCount, customCount, addReviewCount, fieldPermissionCount);
                });

            return delStepCount >= 1 && (delOrgCount >= 1 || delDeptUserCount >= 1 || delUserCount >= 1 || delCustomCount >= 1 || delAddReviewCount >= 1 || delFieldPermissionCount >= 1)
                    ? Result<int>.Ok(delStepCount, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
        }

        /// <summary>
        /// 修改步骤
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateWorkflowStep(WorkflowStepUpsert upsert)
        {
            if (!await IsValidOrgFunction(upsert))
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}OrgFunctionInvalid"));

            var userValidation = await ValidateAssignedUsers(upsert);
            if (userValidation != null)
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}{userValidation}"));

            int insertStepOrgCount = 0;
            int insertStepDeptUserCount = 0;
            int insertStepUserCount = 0;
            int insertStepCustomCount = 0;
            int insertStepAddReviewCount = 0;

            // 加审顺序在表单类型内不可重复（排除自身）
            if (upsert.IsStartStep != 1
                && upsert.Assignment.MatchEnum(Assignment.AddReview)
                && await _workflowStepRepo.IsAddReviewSortOrderExist(long.Parse(upsert.FormTypeId), upsert.stepAddReviewUpsert.SortOrder, long.Parse(upsert.StepId)))
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}AddReviewSortOrderExist"));
            }

            var stepEntity = new WorkflowStepEntity
            {
                StepId = long.Parse(upsert.StepId),
                FormTypeId = long.Parse(upsert.FormTypeId),
                StepNameCn = upsert.StepNameCn,
                StepNameEn = upsert.StepNameEn,
                IsStartStep = upsert.IsStartStep,
                Assignment = upsert.Assignment,
                ReviewMode = upsert.ReviewMode,
                IsReminderEnabled = upsert.IsReminderEnabled,
                ReminderIntervalMinutes = upsert.ReminderIntervalMinutes,
                SortOrder = upsert.SortOrder,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now
            };

            var updateStepCount = await _db.ExecuteInTranAsync(async () =>
            {
                await ReviewTaskLock.AcquireAsync(_db, _localization);
                var stepCount = await _workflowStepRepo.UpdateWorkflowStep(stepEntity);
                await _workflowStepRepo.DeleteWorkflowStepOrg(long.Parse(upsert.StepId));
                await _workflowStepRepo.DeleteWorkflowStepOrgFunction(stepEntity.StepId);
                await _workflowStepRepo.DeleteWorkflowStepDeptUser(long.Parse(upsert.StepId));
                await _workflowStepRepo.DeleteWorkflowStepUser(long.Parse(upsert.StepId));
                await _workflowStepRepo.DeleteWorkflowStepCustom(long.Parse(upsert.StepId));
                await _workflowStepRepo.DeleteWorkflowStepAddReview(long.Parse(upsert.StepId));
                // 如果时开始步骤，则只修改步骤信息
                if (upsert.IsStartStep == 1)
                {
                    return stepCount;
                }

                // 根据不同的步骤指派规则，删除其他选人方式数据，再新增步骤指派规则
                if (upsert.Assignment.MatchEnum(Assignment.Org))
                {
                    var stepOrgEntity = new WorkflowStepOrgEntity()
                    {
                        StepId = long.Parse(upsert.StepId),
                        DeptLeaveId = long.Parse(upsert.stepOrgUpsert.DeptLeaveId),
                        PositionId = long.Parse(upsert.stepOrgUpsert.PositionId),
                        CreatedBy = _loginuser.UserId,
                        CreatedDate = DateTime.Now
                    };
                    insertStepOrgCount = await _workflowStepRepo.InsertWorkflowStepOrg(stepOrgEntity);
                }
                else if (upsert.Assignment.MatchEnum(Assignment.OrgFunction))
                {
                    insertStepOrgCount = await InsertOrgFunction(stepEntity.StepId, upsert.stepOrgFunctionUpsert);
                }
                else if (upsert.Assignment.MatchEnum(Assignment.DeptUser))
                {
                    var stepDeptUserEntity = new WorkflowStepDeptUserEntity()
                    {
                        StepId = long.Parse(upsert.StepId),
                        DepartmentId = long.Parse(upsert.stepDeptUserUpsert.DepartmentId),
                        PositionId = long.Parse(upsert.stepDeptUserUpsert.PositionId),
                        CreatedBy = _loginuser.UserId,
                        CreatedDate = DateTime.Now
                    };
                    insertStepDeptUserCount = await _workflowStepRepo.InsertWorkflowStepDeptUser(stepDeptUserEntity);
                }
                else if (upsert.Assignment.MatchEnum(Assignment.AssignedUser))
                {
                    var stepUserEntity = upsert.stepUserUpsert.UserIds.Select(userId => new WorkflowStepUserEntity
                    {
                        StepId = long.Parse(upsert.StepId),
                        UserId = long.Parse(userId),
                        CreatedBy = _loginuser.UserId,
                        CreatedDate = DateTime.Now
                    }).ToList();
                    insertStepUserCount = await _workflowStepRepo.InsertWorkflowStepUser(stepUserEntity);
                }
                else if (upsert.Assignment.MatchEnum(Assignment.Custom))
                {
                    var stepCustomEntity = new WorkflowStepCustomEntity()
                    {
                        StepId = long.Parse(upsert.StepId),
                        Guidance = upsert.stepCustomUpsert.Guidance,
                        LogicalExplanation = upsert.stepCustomUpsert.LogicalExplanation,
                        CreatedBy = _loginuser.UserId,
                        CreatedDate = DateTime.Now
                    };
                    insertStepCustomCount = await _workflowStepRepo.InsertWorkflowStepCustom(stepCustomEntity);
                }
                else if (upsert.Assignment.MatchEnum(Assignment.AddReview))
                {
                    var stepAddReviewEntity = new WorkflowStepAddReviewEntity()
                    {
                        StepId = long.Parse(upsert.StepId),
                        SortOrder = upsert.stepAddReviewUpsert.SortOrder,
                        CreatedBy = _loginuser.UserId,
                        CreatedDate = DateTime.Now
                    };
                    insertStepAddReviewCount = await _workflowStepRepo.InsertWorkflowStepAddReview(stepAddReviewEntity);
                }
                return stepCount;
            });

            var success = updateStepCount >= 1
                && (upsert.IsStartStep == 1 || insertStepOrgCount >= 1 || insertStepDeptUserCount >= 1 || insertStepUserCount >= 1 || insertStepCustomCount >= 1 || insertStepAddReviewCount >= 1);
            return success
                    ? Result<int>.Ok(updateStepCount, _localization.ReturnMsg($"{_this}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));
        }

        /// <summary>
        /// 查询步骤列表
        /// </summary>
        /// <param name="formTypeId"></param>
        /// <returns></returns>
        public async Task<Result<List<WorkflowStepListDto>>> GetWorkflowStepList(string formTypeId)
        {
            return await _workflowStepRepo.GetWorkflowStepList(formTypeId);
        }

        /// <summary>
        /// 查询步骤实体
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<Result<WorkflowStepDto>> GetWorkflowStepEntity(string stepId)
        {
            var entity = await _workflowStepRepo.GetWorkflowStepEntity(long.Parse(stepId));

            entity.workflowStepOrg = await _workflowStepRepo.GetWorkflowStepOrgEntity(long.Parse(stepId));
            if (entity.Assignment.MatchEnum(Assignment.OrgFunction))
                entity.workflowStepOrgFunction = await _workflowStepRepo.GetWorkflowStepOrgFunction(long.Parse(stepId));
            entity.workflowStepDeptUser = await _workflowStepRepo.GetWorkflowStepDeptUserEntity(long.Parse(stepId));
            entity.workflowStepUser = await _workflowStepRepo.GetWorkflowStepUserEntity(long.Parse(stepId));
            entity.workflowStepCustom = await _workflowStepRepo.GetWorkflowStepCustomEntity(long.Parse(stepId));
            entity.workflowStepAddReview = await _workflowStepRepo.GetWorkflowStepAddReviewEntity(long.Parse(stepId));

            return Result<WorkflowStepDto>.Ok(entity);
        }

        /// <summary>
        /// 更新步骤栏位权限
        /// </summary>
        /// <param name="list"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateStepFieldPermission(List<StepFieldPermissionUpsert> list)
        {
            var insertList = list.Select(fieldper => new StepFieldPermissionEntity
            {
                StepId = long.Parse(fieldper.StepId),
                FieldId = long.Parse(fieldper.FieldId),
                IsVisible = fieldper.IsVisible,
                IsDisabled = fieldper.IsDisabled,
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now
            }).ToList();

            var delCount = await _workflowStepRepo.DeleteStepFieldPermission(long.Parse(list.First().StepId));
            var insertCount = await _workflowStepRepo.InsertStepFieldPermission(insertList);

            return delCount >= 1 || insertCount >= 1
                    ? Result<int>.Ok(insertCount, _localization.ReturnMsg($"{_stepFieldPer}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_stepFieldPer}UpdateFailed"));
        }

        /// <summary>
        /// 覆盖表单类型下全部步骤的栏位权限
        /// </summary>
        /// <param name="formTypeId"></param>
        /// <param name="list"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateAllStepFieldPermission(string formTypeId, List<StepFieldPermissionUpsert> list)
        {
            var stepIds = await _workflowStepRepo.GetNonStartStepIds(long.Parse(formTypeId));
            if (stepIds.Count == 0)
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_stepFieldPer}UpdateFailed"));
            }

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int insertCount = 0;
                foreach (var stepId in stepIds)
                {
                    await _workflowStepRepo.DeleteStepFieldPermission(stepId);

                    var insertList = list.Select(fieldper => new StepFieldPermissionEntity
                    {
                        StepId = stepId,
                        FieldId = long.Parse(fieldper.FieldId),
                        IsVisible = fieldper.IsVisible,
                        IsDisabled = fieldper.IsDisabled,
                        CreatedBy = _loginuser.UserId,
                        CreatedDate = DateTime.Now,
                        ModifiedBy = _loginuser.UserId,
                        ModifiedDate = DateTime.Now
                    }).ToList();

                    insertCount += await _workflowStepRepo.InsertStepFieldPermission(insertList);
                }
                return new { insertCount };
            });
            var insertCount = txResult.insertCount;

            return insertCount >= 1
                    ? Result<int>.Ok(insertCount, _localization.ReturnMsg($"{_stepFieldPer}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_stepFieldPer}UpdateFailed"));
        }

        /// <summary>
        /// 查询步骤栏位权限列表
        /// </summary>
        /// <param name="formTypeId"></param>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<Result<List<StepFieldPermissionDto>>> GetStepFieldPermissionList(string formTypeId, string stepId)
        {
            var list = await _workflowStepRepo.GetStepFieldPermissionList(long.Parse(formTypeId), long.Parse(stepId));
            return Result<List<StepFieldPermissionDto>>.Ok(list);
        }
    }
}
