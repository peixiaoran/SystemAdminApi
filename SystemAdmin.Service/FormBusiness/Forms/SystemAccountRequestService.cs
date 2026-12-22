using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.FormBusiness.Forms.OverseasTripApp.Dto;
using SystemAdmin.Model.FormBusiness.Forms.SystemAccountRequest.Commands;
using SystemAdmin.Model.FormBusiness.Forms.SystemAccountRequest.Dto;
using SystemAdmin.Model.FormBusiness.Forms.SystemAccountRequest.Entity;
using DepartmentDropDto = SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto.DepartmentDropDto;
using NationalityDropDto = SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto.NationalityDropDto;
using SystemAdmin.Repository.FormBusiness.Forms;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Service.FormBusiness.Forms
{
    public class SystemAccountRequestService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<SystemAccountRequestService> _logger;
        private readonly SqlSugarScope _db;
        private readonly FormPermissionChecker _formChecker;
        private readonly SystemAccountRequestRepository _systemAccountRequest;
        private readonly FormManager _formmanger;
        private readonly LocalizationService _localization;
        private readonly string _form = "FormBusiness.Forms.";

        public SystemAccountRequestService(CurrentUser loginuser, ILogger<SystemAccountRequestService> logger, SqlSugarScope db, FormPermissionChecker formchecker, SystemAccountRequestRepository systemAccountRequest, FormManager formmanger, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _formChecker = formchecker;
            _systemAccountRequest = systemAccountRequest;
            _formmanger = formmanger;
            _localization = localization;
        }

        /// <summary>
        /// 厂区下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<SiteDropDto>>> GetSiteDrop()
        {
            var list = await _systemAccountRequest.GetSiteDrop();
            return Result<List<SiteDropDto>>.Ok(list);
        }

        /// <summary>
        /// 部门下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
        {
            var drop = await _systemAccountRequest.GetDepartmentDrop();
            return Result<List<DepartmentDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 国籍下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<NationalityDropDto>>> GetNationalityDrop()
        {
            var drop = await _systemAccountRequest.GetNationalityDrop();
            return Result<List<NationalityDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 系统下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<SystemDropDto>>> GetSystemDrop()
        {
            var list = await _systemAccountRequest.GetSystemDrop();
            return Result<List<SystemDropDto>>.Ok(list);
        }

        /// <summary>
        /// 按系统和厂区查询权限下拉
        /// </summary>
        /// <param name="system"></param>
        /// <param name="site"></param>
        /// <returns></returns>
        public async Task<Result<List<PermissionsDropDto>>> GetPermissionsDrop(string system, string site)
        {
            var list = await _systemAccountRequest.GetPermissionsDrop(system, site);
            return Result<List<PermissionsDropDto>>.Ok(list);
        }

        /// <summary>
        /// 初始化系统账号申请单
        /// </summary>
        /// <param name="formTypeId"></param>
        /// <returns></returns>
        public async Task<Result<SystemAccountRequestDto>> InitSystemAccountRequest(string formTypeId)
        {
            var formId = await _db.ExecuteInTranAsync(async () =>
            {
                var newFormId = await _formmanger.InitFormInstance(long.Parse(formTypeId));

                var header = new SystemAccountRequestEntity()
                {
                    FormId = long.Parse(newFormId),
                    CreatedBy = _loginuser.UserId,
                    CreatedDate = DateTime.Now
                };

                await _systemAccountRequest.InitSystemAccountRequest(header);
                await _formmanger.MatchWorkflowRule(long.Parse(newFormId));
                return newFormId;
            });

            var systemAccountRequestDto = await _systemAccountRequest.GetSystemAccountRequest(long.Parse(formId));
            systemAccountRequestDto.Attachment = await _formmanger.GetAttachmentList(long.Parse(formId));
            systemAccountRequestDto.AddReview = await _formmanger.GetAddReviewList(long.Parse(formId));
            systemAccountRequestDto.ReviewRecord = await _formmanger.GetReviewRecordList(long.Parse(formId));
            systemAccountRequestDto.StepFieldPermission = await _formmanger.GetStepFieldPermissionList(long.Parse(formId), _loginuser.UserId, "Review");
            return Result<SystemAccountRequestDto>.Ok(systemAccountRequestDto);
        }

        /// <summary>
        /// 查询系统账号申请单明细
        /// </summary>
        /// <param name="formId"></param>
        /// <param name="type"></param>
        /// <returns></returns>
        public async Task<Result<SystemAccountRequestDto>> GetSystemAccountRequest(string formId, string type)
        {
            var isCan = await _formChecker.CanView(long.Parse(formId), type);
            if (!isCan)
            {
                return Result<SystemAccountRequestDto>.Failure(400, _localization.ReturnMsg($"{_form}NotCanView"));
            }

            var form = await _systemAccountRequest.GetSystemAccountRequest(long.Parse(formId));
            form.Attachment = await _formmanger.GetAttachmentList(long.Parse(formId));
            form.AddReview = await _formmanger.GetAddReviewList(long.Parse(formId));
            form.ReviewRecord = await _formmanger.GetReviewRecordList(long.Parse(formId));
            form.StepFieldPermission = await _formmanger.GetStepFieldPermissionList(form.FormId, _loginuser.UserId, type);
            return Result<SystemAccountRequestDto>.Ok(form);
        }

        /// <summary>
        /// 保存系统账号申请单
        /// </summary>
        /// <param name="save"></param>
        /// <returns></returns>
        public async Task<Result<int>> SaveSystemAccountRequest(SystemAccountRequestSave save)
        {
            var formId = long.Parse(save.FormId);
            var now = DateTime.Now;

            var entities = save.Systems
                               .Where(item => !string.IsNullOrWhiteSpace(item.System))
                               .GroupBy(item => item.System)
                               .Select(group => group.First())
                               .Select(item => new SystemAccountRequestDetailsEntity()
                               {
                                   FormId = formId,
                                   System = item.System,
                                   Sites = JoinMulti(item.Sites),
                                   Permissions = JoinMulti(item.Permissions),
                                   Rating = item.Rating,
                                   CreatedBy = _loginuser.UserId,
                                   CreatedDate = now,
                                   ModifiedBy = _loginuser.UserId,
                                   ModifiedDate = now
                               }).ToList();

            var header = new SystemAccountRequestEntity()
            {
                FormId = formId,
                RequesterUserDept = save.RequesterUserDept,
                RequesterUserNo = save.RequesterUserNo,
                RequesterUserNameCn = save.RequesterUserNameCn,
                RequesterUserNameEn = save.RequesterUserNameEn,
                RequesterGender = save.RequesterGender,
                NationalityId = save.NationalityId,
                RequesterEmail = save.RequesterEmail,
                Reason = save.Reason,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = now
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                var count = await _systemAccountRequest.SaveSystemAccountRequest(header, entities);
                await _formmanger.SaveFormInstance(formId);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_form}SaveSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_form}SaveFailed"));
        }

        /// <summary>
        /// 多选值去空去重后以逗号拼接
        /// </summary>
        private static string JoinMulti(List<string>? values)
        {
            return string.Join(",", (values ?? new List<string>())
                                    .Where(value => !string.IsNullOrWhiteSpace(value))
                                    .Select(value => value.Trim())
                                    .Distinct());
        }
    }
}
