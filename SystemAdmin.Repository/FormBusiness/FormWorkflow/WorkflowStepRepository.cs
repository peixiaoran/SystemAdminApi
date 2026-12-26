using Mapster;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Dto;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;

namespace SystemAdmin.Repository.FormBusiness.FormWorkflow
{
    public class WorkflowStepRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;

        public WorkflowStepRepository(SqlSugarScope db, Language lang)
        {
            _db = db;
            _lang = lang;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<List<FormGroupDropDto>> GetFormGroupDrop()
        {
            return await _db.Queryable<FormGroupEntity>()
                            .With(SqlWith.NoLock)
                            .OrderBy(formgroup => formgroup.SortOrder)
                            .Select(formgroup => new FormGroupDropDto
                            {
                                FormGroupId = formgroup.FormGroupId,
                                FormGroupName = _lang.Locale == "zh-CN"
                                                ? formgroup.FormGroupNameCn
                                                : formgroup.FormGroupNameEn,
                            }).ToListAsync();
        }

        /// <summary>
        /// 表单类型下拉
        /// </summary>
        /// <param name="fromGroupId"></param>
        /// <returns></returns>
        public async Task<List<FormTypeDropDto>> GetFormTypeDrop(long fromGroupId)
        {
            return await _db.Queryable<FormTypeEntity>()
                            .With(SqlWith.NoLock)
                            .Where(formtype => formtype.FormGroupId == fromGroupId)
                            .OrderBy(formtype => formtype.SortOrder)
                            .Select(formtype => new FormTypeDropDto
                            {
                                FormTypeId = formtype.FormTypeId,
                                FormTypeName = _lang.Locale == "zh-CN"
                                               ? formtype.FormTypeNameCn
                                               : formtype.FormTypeNameEn,
                            }).ToListAsync();
        }

        /// <summary>
        /// 步骤指派规则下拉
        /// </summary>
        /// <returns></returns>
        public async Task<List<AssignmentDropDto>> GetAssignmentDrop()
        {
            return await _db.Queryable<DictionaryInfoEntity>()
                            .With(SqlWith.NoLock)
                            .Where(dic => dic.DicType == "Assignment")
                            .OrderBy(dic => dic.SortOrder)
                            .Select(dic => new AssignmentDropDto
                            {
                                AssignmentCode = dic.DicCode,
                                AssignmentName = _lang.Locale == "zh-CN"
                                                 ? dic.DicNameCn
                                                 : dic.DicNameEn,
                            }).ToListAsync();
        }

        /// <summary>
        /// 步骤审批方式下拉
        /// </summary>
        /// <returns></returns>
        public async Task<List<ReviewModeDropDto>> GetReviewModeDrop()
        {
            return await _db.Queryable<DictionaryInfoEntity>()
                            .With(SqlWith.NoLock)
                            .OrderBy(dic => dic.SortOrder)
                            .Where(dic => dic.DicType == "ReviewMode")
                            .Select(dic => new ReviewModeDropDto
                            {
                                ReviewModeCode = dic.DicCode,
                                ReviewModeName = _lang.Locale == "zh-CN"
                                                 ? dic.DicNameCn
                                                 : dic.DicNameEn,
                            }).ToListAsync();
        }

        /// <summary>
        /// 部门树下拉
        /// </summary>
        /// <returns></returns>
        public async Task<List<DepartmentDropDto>> GetDepartmentDrop()
        {
            return await _db.Queryable<DepartmentInfoEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<DepartmentLevelEntity>((dept, deptlevel) => dept.DepartmentLevelId == deptlevel.DepartmentLevelId)
                            .OrderBy(dept => dept.SortOrder)
                            .Select((dept, deptlevel) => new DepartmentDropDto
                            {
                                DepartmentId = dept.DepartmentId,
                                DepartmentName = _lang.Locale == "zh-CN"
                                                 ? dept.DepartmentNameCn
                                                 : dept.DepartmentNameEn,
                                ParentId = dept.ParentId,
                            }).ToTreeAsync(menu => menu.DepartmentChildList, menu => menu.ParentId, null);
        }

        /// <summary>
        /// 部门级别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<List<DepartmentLevelDropDto>> GetDepartmentLevelDrop()
        {
            return await _db.Queryable<DepartmentLevelEntity>()
                            .With(SqlWith.NoLock)
                            .OrderBy(deptlevel => deptlevel.SortOrder)
                            .Select(deptlevel => new DepartmentLevelDropDto
                            {
                                DepartmentLevelId = deptlevel.DepartmentLevelId,
                                DepartmentLevelName = _lang.Locale == "zh-CN"
                                                      ? deptlevel.DepartmentLevelNameCn
                                                      : deptlevel.DepartmentLevelNameEn
                            }).ToListAsync();
        }

        /// <summary>
        /// 职级下拉
        /// </summary>
        /// <returns></returns>
        public async Task<List<PositionDropDto>> GetPositionDrop()
        {
            return await _db.Queryable<PositionInfoEntity>()
                            .With(SqlWith.NoLock)
                            .OrderBy(position => position.SortOrder)
                            .Select((position) => new PositionDropDto
                            {
                                PositionId = position.PositionId,
                                PositionName = _lang.Locale == "zh-CN"
                                               ? position.PositionNameCn
                                               : position.PositionNameEn
                            }).ToListAsync();
        }

        /// <summary>
        /// 查询用户分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<UserInfoDto>> GetUserInfoPage(GetUserInfoPage getPage)
        {
            RefAsync<int> totalCount = 0;
            var query = _db.Queryable<UserInfoEntity>()
                           .With(SqlWith.NoLock)
                           .InnerJoin<DepartmentInfoEntity>((user, dept) => user.DepartmentId == dept.DepartmentId)
                           .InnerJoin<PositionInfoEntity>((user, dept, position) => user.PositionId == position.PositionId)
                           .InnerJoin<UserLaborEntity>((user, dept, position, labor) => user.LaborId == labor.LaborId)
                           .Where((user, dept, position, labor) => user.IsEmployed == 1 && user.IsFreeze == 0);

            // 用户工号
            if (!string.IsNullOrEmpty(getPage.UserNo))
            {
                query = query.Where((user, dept, position, labor) => user.UserNo.Contains(getPage.UserNo));
            }
            // 用户姓名
            if (!string.IsNullOrEmpty(getPage.UserName))
            {
                query = query.Where((user, dept, position, labor) =>
                    user.UserNameCn.Contains(getPage.UserName) ||
                    user.UserNameEn.Contains(getPage.UserName));
            }

            // 排序：按姓名（中文取中文名，英文取英文名），同名再按工号保证分页稳定
            if (_lang.Locale == "zh-CN")
            {
                query = query.OrderBy((user, dept, position, labor) => user.UserNameCn)
                             .OrderBy((user, dept, position, labor) => user.UserNo);
            }
            else
            {
                query = query.OrderBy((user, dept, position, labor) => user.UserNameEn)
                             .OrderBy((user, dept, position, labor) => user.UserNo);
            }

            var page = await query.Select((user, dept, position, labor) => new UserInfoDto
            {
                UserId = user.UserId,
                UserNo = user.UserNo,
                UserName = _lang.Locale == "zh-CN"
                           ? user.UserNameCn
                           : user.UserNameEn,
                DepartmentName = _lang.Locale == "zh-CN"
                           ? dept.DepartmentNameCn
                           : dept.DepartmentNameEn,
                PositionName = _lang.Locale == "zh-CN"
                           ? position.PositionNameCn
                           : position.PositionNameEn,
                LaborName = _lang.Locale == "zh-CN"
                           ? labor.LaborNameCn
                           : labor.LaborNameEn,
                IsAgent = user.IsAgent,
                IsReview = user.IsReview,
            }).ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);
            return ResultPaged<UserInfoDto>.Ok(page, totalCount, "");
        }

        /// <summary>
        /// 新增步骤
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> InsertWorkflowStep(WorkflowStepEntity entity)
        {
            return await _db.Insertable(entity).ExecuteCommandAsync();
        }

        /// <summary>
        /// 新增步骤-组织架构
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> InsertWorkflowStepOrg(WorkflowStepOrgEntity entity)
        {
            return await _db.Insertable(entity).ExecuteCommandAsync();
        }

        /// <summary>
        ///  新增步骤-指定部门用户级别
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> InsertWorkflowStepDeptUser(WorkflowStepDeptUserEntity entity)
        {
            return await _db.Insertable(entity).ExecuteCommandAsync();
        }

        /// <summary>
        /// 新增步骤-指定用户
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> InsertWorkflowStepUser(List<WorkflowStepUserEntity> entity)
        {
            return await _db.Insertable(entity).ExecuteCommandAsync();
        }

        /// <summary>
        /// 新增步骤-自定义逻辑
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> InsertWorkflowStepCustom(WorkflowStepCustomEntity entity)
        {
            return await _db.Insertable(entity).ExecuteCommandAsync();
        }

        /// <summary>
        /// 新增步骤-加审规则
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> InsertWorkflowStepAddReview(WorkflowStepAddReviewEntity entity)
        {
            return await _db.Insertable(entity).ExecuteCommandAsync();
        }

        /// <summary>
        /// 查询同一表单类型下是否已有其他加审步骤使用该加审顺序（撞号会导致两个步骤指向同一个加审人）
        /// </summary>
        /// <param name="formTypeId">表单类型Id</param>
        /// <param name="sortOrder">加审顺序</param>
        /// <param name="excludeStepId">排除的步骤Id（修改时排除自身）</param>
        /// <returns></returns>
        public async Task<bool> IsAddReviewSortOrderExist(long formTypeId, int sortOrder, long? excludeStepId = null)
        {
            return await _db.Queryable<WorkflowStepAddReviewEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<WorkflowStepEntity>((stepaddreview, step) => stepaddreview.StepId == step.StepId)
                            .Where((stepaddreview, step) => step.FormTypeId == formTypeId
                                                         && stepaddreview.SortOrder == sortOrder
                                                         && (excludeStepId == null || stepaddreview.StepId != excludeStepId))
                            .AnyAsync();
        }

        /// <summary>
        /// 查询步骤是否有规则配置
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<bool> GetWorkflowRuleStepIsExist(long stepId)
        {
            return await _db.Queryable<WorkflowRuleStepEntity>()
                            .With(SqlWith.NoLock)
                            .Where(rule => rule.CurrentStepId == stepId || rule.NextStepId == stepId)
                            .AnyAsync();
        }

        /// <summary>
        /// 删除步骤
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<int> DeleteWorkflowStep(long stepId)
        {
            return await _db.Deleteable<WorkflowStepEntity>()
                            .Where(stepinfo => stepinfo.StepId == stepId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 删除步骤-组织架构
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<int> DeleteWorkflowStepOrg(long stepId)
        {
            return await _db.Deleteable<WorkflowStepOrgEntity>()
                            .Where(steporg => steporg.StepId == stepId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 删除步骤-指定部门用户级别
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<int> DeleteWorkflowStepDeptUser(long stepId)
        {
            return await _db.Deleteable<WorkflowStepDeptUserEntity>()
                            .Where(stepdeptuser => stepdeptuser.StepId == stepId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 删除步骤-指定用户
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<int> DeleteWorkflowStepUser(long stepId)
        {
            return await _db.Deleteable<WorkflowStepUserEntity>()
                            .Where(stepuser => stepuser.StepId == stepId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 删除步骤-自定义逻辑
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<int> DeleteWorkflowStepCustom(long stepId)
        {
            return await _db.Deleteable<WorkflowStepCustomEntity>()
                            .Where(stepcustom => stepcustom.StepId == stepId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 删除步骤-加审规则
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<int> DeleteWorkflowStepAddReview(long stepId)
        {
            return await _db.Deleteable<WorkflowStepAddReviewEntity>()
                            .Where(stepaddreview => stepaddreview.StepId == stepId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 删除步骤字段权限
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<int> DeleteStepFieldPermission(long stepId)
        {
            return await _db.Deleteable<StepFieldPermissionEntity>()
                            .Where(fielper => fielper.StepId == stepId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 修改步骤
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> UpdateWorkflowStep(WorkflowStepEntity entity)
        {
            return await _db.Updateable(entity)
                            .IgnoreColumns(stepinfo => new
                            {
                                stepinfo.StepId,
                                stepinfo.FormTypeId,
                                stepinfo.CreatedBy,
                                stepinfo.CreatedDate,
                            }).Where(stepinfo => stepinfo.StepId == entity.StepId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 查询步骤列表
        /// </summary>
        /// <param name="formTypeId"></param>
        /// <returns></returns>
        public async Task<Result<List<WorkflowStepListDto>>> GetWorkflowStepList(string formTypeId)
        {
            var list = await _db.Queryable<WorkflowStepEntity>()
                                .With(SqlWith.NoLock)
                                .InnerJoin<DictionaryInfoEntity>((stepinfo, dic) => dic.DicType == "Assignment" && stepinfo.Assignment == dic.DicCode)
                                .Where((stepinfo, dic) => stepinfo.FormTypeId == long.Parse(formTypeId))
                                .OrderBy((stepinfo, dic) => stepinfo.SortOrder)
                                .Select((stepinfo, dic) => new WorkflowStepListDto()
                                {
                                    StepId = stepinfo.StepId,
                                    FormTypeId = long.Parse(formTypeId),
                                    StepNameCn = stepinfo.StepNameCn,
                                    StepNameEn = stepinfo.StepNameEn,
                                    Assignment = dic.DicCode,
                                    AssignmentName = _lang.Locale == "zh-CN"
                                                     ? dic.DicNameCn
                                                     : dic.DicNameEn,
                                    IsStartStep = stepinfo.IsStartStep,
                                    SortOrder = stepinfo.SortOrder,
                                }).ToListAsync();
            return Result<List<WorkflowStepListDto>>.Ok(list.Adapt<List<WorkflowStepListDto>>());
        }

        /// <summary>
        /// 查询步骤实体
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<WorkflowStepDto> GetWorkflowStepEntity(long stepId)
        {
            var entity = await _db.Queryable<WorkflowStepEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(stepinfo => stepinfo.StepId == stepId)
                                  .OrderBy(stepinfo => stepinfo.CreatedDate)
                                  .FirstAsync();
            return entity.Adapt<WorkflowStepDto>();
        }

        /// <summary>
        /// 查询步骤-组织架构实体
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<WorkflowStepOrgDto> GetWorkflowStepOrgEntity(long stepId)
        {
            var entity = await _db.Queryable<WorkflowStepOrgEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(steporg => steporg.StepId == stepId)
                                  .FirstAsync();
            return entity.Adapt<WorkflowStepOrgDto>();
        }

        public async Task<WorkflowStepOrgFunctionDto?> GetWorkflowStepOrgFunction(long stepId)
        {
            var config = await _db.Queryable<WorkflowStepOrgFunctionEntity>()
                .FirstAsync(row => row.StepId == stepId);
            return config?.Adapt<WorkflowStepOrgFunctionDto>();
        }

        public Task<int> InsertWorkflowStepOrgFunction(WorkflowStepOrgFunctionEntity entity)
            => _db.Insertable(entity).ExecuteCommandAsync();

        public Task<int> DeleteWorkflowStepOrgFunction(long stepId)
            => _db.Deleteable<WorkflowStepOrgFunctionEntity>().Where(row => row.StepId == stepId).ExecuteCommandAsync();

        /// <summary>
        /// 查询步骤-指定部门用户级别实体
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<WorkflowStepDeptUserDto> GetWorkflowStepDeptUserEntity(long stepId)
        {
            var entity = await _db.Queryable<WorkflowStepDeptUserEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(stepdeptuser => stepdeptuser.StepId == stepId)
                                  .FirstAsync();
            return entity.Adapt<WorkflowStepDeptUserDto>();
        }

        /// <summary>
        /// 查询步骤-指定用户实体
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<List<WorkflowStepUserDto>> GetWorkflowStepUserEntity(long stepId)
        {
            return await _db.Queryable<WorkflowStepUserEntity>()
                            .With(SqlWith.NoLock)
                            .LeftJoin<UserInfoEntity>((stepuser, user) => stepuser.UserId == user.UserId)
                            .Where((stepuser, user) => stepuser.StepId == stepId)
                            .OrderBy((stepuser, user) => stepuser.UserId)
                            .Select((stepuser, user) => new WorkflowStepUserDto
                            {
                                StepId = stepuser.StepId,
                                UserId = stepuser.UserId,
                                UserNo = user.UserNo,
                                UserName = _lang.Locale == "zh-CN" ? user.UserNameCn : user.UserNameEn
                            })
                            .ToListAsync();
        }

        /// <summary>
        /// 查询步骤-自定义实体
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<WorkflowStepCustomDto> GetWorkflowStepCustomEntity(long stepId)
        {
            var entity = await _db.Queryable<WorkflowStepCustomEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(stepcustom => stepcustom.StepId == stepId)
                                  .FirstAsync();
            return entity.Adapt<WorkflowStepCustomDto>();
        }

        /// <summary>
        /// 查询步骤-加审规则实体
        /// </summary>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<WorkflowStepAddReviewDto> GetWorkflowStepAddReviewEntity(long stepId)
        {
            var entity = await _db.Queryable<WorkflowStepAddReviewEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(stepaddreview => stepaddreview.StepId == stepId)
                                  .FirstAsync();
            return entity.Adapt<WorkflowStepAddReviewDto>();
        }

        /// <summary>
        /// 查询表单类型下非开始步骤的步骤Id列表
        /// </summary>
        /// <param name="formTypeId"></param>
        /// <returns></returns>
        public async Task<List<long>> GetNonStartStepIds(long formTypeId)
        {
            return await _db.Queryable<WorkflowStepEntity>()
                            .With(SqlWith.NoLock)
                            .Where(stepinfo => stepinfo.FormTypeId == formTypeId && stepinfo.IsStartStep != 1)
                            .Select(stepinfo => stepinfo.StepId)
                            .ToListAsync();
        }

        /// <summary>
        /// 新增步骤栏位权限
        /// </summary>
        /// <param name="list"></param>
        /// <returns></returns>
        public async Task<int> InsertStepFieldPermission(List<StepFieldPermissionEntity> list)
        {
            return await _db.Insertable(list).ExecuteCommandAsync();
        }

        /// <summary>
        /// 查询步骤栏位权限列表
        /// </summary>
        /// <param name="formTypeId"></param>
        /// <param name="stepId"></param>
        /// <returns></returns>
        public async Task<List<StepFieldPermissionDto>> GetStepFieldPermissionList(long formTypeId, long stepId)
        {
            var list = await _db.Queryable<FormTypeFieldEntity>()
                                .With(SqlWith.NoLock)
                                .LeftJoin<StepFieldPermissionEntity>((formfield, fieldper) => formfield.FieldId == fieldper.FieldId && fieldper.StepId == stepId)
                                .Where((formfield, fieldper) => formfield.FormTypeId == formTypeId)
                                .OrderBy((formfield, fieldper) => formfield.SortOrder)
                                .Select((formfield, fieldper) => new StepFieldPermissionDto()
                                {
                                    StepId = stepId,
                                    FieldId = formfield.FieldId,
                                    FieldName = _lang.Locale == "zh-CN"
                                                ? formfield.FieldNameCn
                                                : formfield.FieldNameEn,
                                    IsVisible = fieldper.IsVisible,
                                    IsDisabled = fieldper.IsDisabled,
                                }).ToListAsync();
            return list.Adapt<List<StepFieldPermissionDto>>();
        }
    }
}
