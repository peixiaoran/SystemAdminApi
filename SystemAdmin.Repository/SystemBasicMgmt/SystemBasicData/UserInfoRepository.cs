using Mapster;
using SqlSugar;
using System.Data;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Entity;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;

namespace SystemAdmin.Repository.SystemBasicMgmt.SystemBasicData
{
    public class UserInfoRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;
        private readonly LocalizationService _localization;
        private readonly string _thisExcel = "SystemBasicMgmt.SystemBasicData.UserExcel_";

        public UserInfoRepository(SqlSugarScope db, Language lang, LocalizationService localization)
        {
            _db = db;
            _lang = lang;
            _localization = localization;
        }

        /// <summary>
        /// 国籍下拉
        /// </summary>
        /// <returns></returns>
        public async Task<List<NationalityDropDto>> GetNationalityDrop()
        {
            return await _db.Queryable<NationalityInfoEntity>()
                            .With(SqlWith.NoLock)
                            .Select(nation => new NationalityDropDto
                            {
                                NationalityId = nation.NationalityId,
                                NationName = _lang.Locale == "zh-CN"
                                             ? nation.NationNameCn
                                             : nation.NationNameEn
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
                            .OrderBy(position => position.CreatedDate)
                            .Select((position) => new PositionDropDto
                            {
                                PositionId = position.PositionId,
                                PositionName = _lang.Locale == "zh-CN"
                                               ? position.PositionNameCn
                                               : position.PositionNameEn
                            }).ToListAsync();
        }

        /// <summary>
        /// 职业下拉
        /// </summary>
        /// <returns></returns>
        public async Task<List<UserLaborDropDto>> GetLaborDrop()
        {
            var query = _db.Queryable<UserLaborEntity>().With(SqlWith.NoLock);
            if (_lang.Locale == "zh-CN")
            {
                query = query.OrderBy(labor => labor.LaborNameCn);
            }
            else
            {
                query = query.OrderBy(labor => labor.LaborNameEn);
            }

            return await query.Select(labor => new UserLaborDropDto
            {
                LaborId = labor.LaborId,
                LaborName = _lang.Locale == "zh-CN"
                            ? labor.LaborNameCn
                            : labor.LaborNameEn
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
        /// 角色下拉
        /// </summary>
        /// <returns></returns>
        public async Task<List<RoleInfoDropDto>> GetRoleDrop()
        {
            return await _db.Queryable<RoleInfoEntity>()
                            .With(SqlWith.NoLock)
                            .Select(role => new RoleInfoDropDto
                            {
                                RoleId = role.RoleId,
                                RoleName = _lang.Locale == "zh-CN"
                                           ? role.RoleNameCn
                                           : role.RoleNameEn,
                            }).ToListAsync();
        }

        /// <summary>
        /// 新增用户
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> InsertUserInfo(UserInfoEntity entity)
        {
            return await _db.Insertable(entity).ExecuteCommandAsync();
        }

        /// <summary>
        /// 新增用户角色
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> InsertUserRole(UserRoleEntity entity)
        {
            return await _db.Insertable(entity).ExecuteCommandAsync();
        }

        /// <summary>
        /// 删除用户
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public async Task<int> DeleteUserInfo(long userId)
        {
            return await _db.Deleteable<UserInfoEntity>()
                            .Where(user => user.UserId == userId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 删除用户角色对照信息
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public async Task<int> DeleteUserRoleInfo(long userId)
        {
            return await _db.Deleteable<UserRoleEntity>()
                            .Where(user => user.UserId == userId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 删除用户代理
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public async Task<int> DeleteUserAgent(long userId)
        {
            return await _db.Deleteable<UserAgentEntity>()
                            .Where(useragent => useragent.AgentUserId == userId || useragent.SubstituteUserId == userId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 删除用户兼任
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public async Task<int> DeleteUserPartTime(long userId)
        {
            return await _db.Deleteable<UserPartTimeEntity>()
                            .Where(useragent => useragent.UserId == userId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 删除用户账号锁定记录
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public async Task<int> DeleteUserLock(long userId)
        {
            return await _db.Deleteable<UserLockEntity>()
                            .Where(formbind => formbind.UserId == userId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 修改用户
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> UpdateUserInfo(UserInfoEntity entity)
        {
            return await _db.Updateable(entity)
                            .IgnoreColumns(user => new
                            {
                                user.UserId,
                                user.CreatedBy,
                                user.CreatedDate,
                                user.IsAgent,
                                user.IsPartTime,
                            }).Where(user => user.UserId == entity.UserId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 修改用户角色
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> UpdateUserRoleInfo(UserRoleEntity entity)
        {
            return await _db.Updateable(entity)
                            .IgnoreColumns(userrole => new
                            {
                                userrole.UserId,
                                userrole.CreatedBy,
                                userrole.CreatedDate,
                            }).Where(userrole => userrole.UserId == entity.UserId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 修改用户头像
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="userAvatar"></param>
        /// <returns></returns>
        public async Task<int> UpdateUserAvatar(long userId, string userAvatar)
        {
            return await _db.Updateable<UserInfoEntity>()
                            .SetColumns(user => user.AvatarAddress == userAvatar)
                            .Where(user => user.UserId == userId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 查询用户实体
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public async Task<UserInfoEntityDto> GetUserInfoEntity(long userId)
        {
            var entity = await _db.Queryable<UserInfoEntity>()
                                  .With(SqlWith.NoLock)
                                  .InnerJoin<UserRoleEntity>((user, userrole) => user.UserId == userrole.UserId)
                                  .InnerJoin<RoleInfoEntity>((user, userrole, role) => userrole.RoleId == role.RoleId)
                                  .Where(user => user.UserId == userId)
                                  .Select((user, userrole, role) => new UserInfoEntityDto
                                  {
                                      UserId = user.UserId,
                                      UserNo = user.UserNo,
                                      UserNameCn = user.UserNameCn,
                                      UserNameEn = user.UserNameEn,
                                      Gender = user.Gender,
                                      LoginNo = user.LoginNo,
                                      DepartmentId = user.DepartmentId,
                                      LaborId = user.LaborId,
                                      PositionId = user.PositionId,
                                      RoleId = role.RoleId,
                                      HireDate = Convert.ToDateTime(user.HireDate).ToString("yyyy-MM-dd"),
                                      NationalityId = user.NationalityId,
                                      AvatarAddress = user.AvatarAddress,
                                      Email = user.Email,
                                      PhoneNumber = user.PhoneNumber,
                                      IsEmployed = user.IsEmployed,
                                      IsReview = user.IsReview,
                                      IsRealtimeNotification = user.IsRealtimeNotification,
                                      IsScheduledNotification = user.IsScheduledNotification,
                                      NoticeLanguage = user.NoticeLanguage,
                                      IsAgent = user.IsAgent,
                                      IsPartTime = user.IsPartTime,
                                      IsFreeze = user.IsFreeze
                                  }).FirstAsync();
            return entity.Adapt<UserInfoEntityDto>();
        }

        /// <summary>
        /// 查询用户分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<UserInfoPageDto>> GetUserInfoPage(GetUserInfoPage getPage)
        {
            RefAsync<int> totalCount = 0;
            var query = _db.Queryable<UserInfoEntity>()
                           .With(SqlWith.NoLock)
                           .InnerJoin<UserRoleEntity>((user, userrole) => user.UserId == userrole.UserId)
                           .InnerJoin<DepartmentInfoEntity>((user, userrole, dept) => user.DepartmentId == dept.DepartmentId)
                           .InnerJoin<PositionInfoEntity>((user, userrole, dept, position) => user.PositionId == position.PositionId)
                           .InnerJoin<NationalityInfoEntity>((user, userrole, dept, position, nation) => user.NationalityId == nation.NationalityId);

            // 用户工号
            if (!string.IsNullOrEmpty(getPage.UserNo))
            {
                query = query.Where(user => user.UserNo.Contains(getPage.UserNo));
            }
            // 用户姓名
            if (!string.IsNullOrEmpty(getPage.UserName))
            {
                query = query.Where(user => user.UserNameCn.Contains(getPage.UserName) || user.UserNameEn.Contains(getPage.UserName));
            }
            // 部门Id
            if (!string.IsNullOrEmpty(getPage.DepartmentId))
            {
                query = query.Where(user => user.DepartmentId == long.Parse(getPage.DepartmentId));
            }

            // 排序：职级 + 是否审批（1优先） + 入职时间
            query = query.OrderBy((user, userrole, dept, position, nation) => position.SortOrder)
                         .OrderByDescending((user, userrole, dept, position, nation) => user.IsReview)
                         .OrderBy((user, userrole, dept, position, nation) => user.HireDate);

            var page = await query.Select((user, userrole, dept, position, nation) => new UserInfoPageDto
            {
                UserId = user.UserId,
                DepartmentId = user.DepartmentId,
                DepartmentName = _lang.Locale == "zh-CN"
                                 ? dept.DepartmentNameCn
                                 : dept.DepartmentNameEn,
                UserNo = user.UserNo,
                UserNameCn = user.UserNameCn,
                UserNameEn = user.UserNameEn,
                PositionName = _lang.Locale == "zh-CN"
                                 ? position.PositionNameCn
                                 : position.PositionNameEn,
                Gender = user.Gender,
                IsEmployed = user.IsEmployed,
                IsReview = user.IsReview,
                IsFreeze = user.IsFreeze
            }).ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);
            return ResultPaged<UserInfoPageDto>.Ok(page, totalCount, "");
        }

        /// <summary>
        /// 分页查询离职交接人员
        /// </summary>
        public async Task<ResultPaged<UserInfoPageDto>> GetReviewHandoverUserPage(GetReviewHandoverUserPage getPage, long excludeUserId)
        {
            RefAsync<int> total = 0;
            var page = await ReviewHandoverUserQuery(getPage, excludeUserId).ToPageListAsync(getPage.PageIndex, getPage.PageSize, total);
            return ResultPaged<UserInfoPageDto>.Ok(page, total, "");
        }

        /// <summary>
        /// 构建离职交接人员查询
        /// </summary>
        internal ISugarQueryable<UserInfoPageDto> ReviewHandoverUserQuery(GetReviewHandoverUserPage getPage, long excludeUserId)
        {
            var now = DateTime.Now;
            var query = _db.Queryable<UserInfoEntity>()
                .LeftJoin<DepartmentInfoEntity>((user, dept) => user.DepartmentId == dept.DepartmentId)
                .LeftJoin<PositionInfoEntity>((user, dept, position) => user.PositionId == position.PositionId)
                .Where(user => user.UserId != excludeUserId && user.IsEmployed == 1 && user.IsFreeze == 0)
                .WhereIF(getPage.HandoverAgent, user => !SqlFunc.Subqueryable<UserAgentEntity>()
                    .Where(agent => agent.SubstituteUserId == user.UserId && agent.AgentUserId != excludeUserId &&
                        agent.StartTime <= now && now < agent.EndTime).Any())
                .WhereIF(!string.IsNullOrWhiteSpace(getPage.UserNo), user => user.UserNo.Contains(getPage.UserNo))
                .WhereIF(!string.IsNullOrWhiteSpace(getPage.UserName), user => user.UserNameCn.Contains(getPage.UserName) || user.UserNameEn.Contains(getPage.UserName))
                .OrderBy(user => user.UserNo).OrderBy(user => user.UserId);
            return query.Select((user, dept, position) => new UserInfoPageDto
            {
                UserId = user.UserId, UserNo = user.UserNo, UserNameCn = user.UserNameCn, UserNameEn = user.UserNameEn,
                DepartmentName = _lang.Locale == "zh-CN" ? dept.DepartmentNameCn : dept.DepartmentNameEn,
                PositionName = _lang.Locale == "zh-CN" ? position.PositionNameCn : position.PositionNameEn
            });
        }

        /// <summary>
        /// 查询用户密码
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public async Task<UserInfoEntity> GetUserPasswordAndSalt(long userId)
        {
            return await _db.Queryable<UserInfoEntity>()
                            .With(SqlWith.NoLock)
                            .Where(user => user.UserId == userId)
                            .Select(user => new UserInfoEntity
                            {
                                PassWord = user.PassWord,
                                PwdSalt = user.PwdSalt
                            }).FirstAsync();
        }

        /// <summary>
        /// 工号是否重复
        /// </summary>
        /// <param name="userNo"></param>
        /// <param name="loginNo"></param>
        /// <returns></returns>
        public async Task<bool> UserNoIsExist(string userNo, string loginNo)
        {
            return await _db.Queryable<UserInfoEntity>()
                            .With(SqlWith.NoLock)
                            .Where(user => user.UserNo == userNo || user.LoginNo == loginNo)
                            .AnyAsync();
        }

        /// <summary>
        /// 查询用户信息列表（导出Excel）
        /// </summary>
        /// <param name="getUserExcel"></param>
        /// <returns></returns>
        public async Task<DataTable> GetUserInfoExcel(GetUserInfoExcel getUserExcel)
        {
            var query = _db.Queryable<UserInfoEntity>()
                           .With(SqlWith.NoLock)
                           .InnerJoin<UserRoleEntity>((user, userrole) => user.UserId == userrole.UserId)
                           .InnerJoin<DepartmentInfoEntity>((user, userrole, dept) => user.DepartmentId == dept.DepartmentId)
                           .InnerJoin<PositionInfoEntity>((user, userrole, dept, position) => user.PositionId == position.PositionId)
                           .InnerJoin<NationalityInfoEntity>((user, userrole, dept, position, nation) => user.NationalityId == nation.NationalityId);

            // 用户工号
            if (!string.IsNullOrEmpty(getUserExcel.UserNo))
            {
                query = query.Where(user => user.UserNo.Contains(getUserExcel.UserNo));
            }
            // 用户姓名
            if (!string.IsNullOrEmpty(getUserExcel.UserName))
            {
                query = query.Where(user => user.UserNameCn.Contains(getUserExcel.UserName) || user.UserNameEn.Contains(getUserExcel.UserName));
            }
            // 部门Id
            if (!string.IsNullOrEmpty(getUserExcel.DepartmentId))
            {
                query = query.Where(user => user.DepartmentId == long.Parse(getUserExcel.DepartmentId));
            }

            // 排序
            query = query.OrderBy((user, userrole, dept, position, nation) => new { position.SortOrder, user.HireDate });

            return await query.Select((user, userrole, dept, position, nation) =>
                               new UserInfoExcelDto
                               {
                                   DepartmentName = _lang.Locale == "zh-CN"
                                                    ? dept.DepartmentNameCn
                                                    : dept.DepartmentNameEn,
                                   UserNo = user.UserNo,
                                   UserNameCn = user.UserNameCn,
                                   UserNameEn = user.UserNameEn,
                                   PositionName = _lang.Locale == "zh-CN"
                                                    ? position.PositionNameCn
                                                    : position.PositionNameEn,
                                   HireDate = user.HireDate,
                                   GenderName = user.Gender == 1
                                                    ? _localization.ReturnMsg($"{_thisExcel}GenderMale")
                                                    : _localization.ReturnMsg($"{_thisExcel}GenderFemale"),
                                   NationalityName = _lang.Locale == "zh-CN"
                                                    ? nation.NationNameCn
                                                    : nation.NationNameEn,
                                   Email = user.Email,
                                   PhoneNumber = user.PhoneNumber,
                                   IsEmployedName = user.IsEmployed == 1
                                                    ? _localization.ReturnMsg($"{_thisExcel}IsEmployedCurrent")
                                                    : _localization.ReturnMsg($"{_thisExcel}IsEmployedFormer"),
                                   IsReviewName = user.IsReview == 1
                                                    ? _localization.ReturnMsg($"{_thisExcel}IsReviewRequired")
                                                    : _localization.ReturnMsg($"{_thisExcel}IsReviewNorequired"),
                                   IsFreezeName = user.IsFreeze == 1
                                                    ? _localization.ReturnMsg($"{_thisExcel}IsReviewFrozen")
                                                    : _localization.ReturnMsg($"{_thisExcel}IsFreezeNormal"),
                               }).ToDataTableAsync();
        }
    }
}
