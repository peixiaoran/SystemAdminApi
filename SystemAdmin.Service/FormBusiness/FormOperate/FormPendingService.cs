using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.FormBusiness.FormOperate.Dto;
using SystemAdmin.Model.FormBusiness.FormOperate.Queries;
using SystemAdmin.Repository.FormBusiness.FormOperate;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Service.FormBusiness.FormOperate
{
    public class FormPendingService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<FormPendingService> _logger;
        private readonly SqlSugarScope _db;
        private readonly FormPermissionChecker _formChecker;
        private readonly FormReviewAction _formReviewAction;
        private readonly FormPendingRepository _formPendingRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "FormBusiness.FormOperate.FormPending";

        public FormPendingService(CurrentUser loginuser, ILogger<FormPendingService> logger, SqlSugarScope db, FormPermissionChecker formChecker, FormReviewAction formReviewAction, FormPendingRepository formPendingRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _formChecker = formChecker;
            _formReviewAction = formReviewAction;
            _formPendingRepo = formPendingRepo;
            _localization = localization;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            var drop = await _formPendingRepo.GetFormGroupDrop();
            return Result<List<FormGroupDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 表单类别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop(string formGroupId)
        {
            var drop = await _formPendingRepo.GetFormTypeDrop(long.Parse(formGroupId));
            return Result<List<FormTypeDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 查询待送审分页
        /// </summary>
        /// <returns></returns>
        public async Task<ResultPaged<FormPendingDto>> GetPendingSubmitPage(GetFormPendingPage getpage)
        {
            return await _formPendingRepo.GetPendingSubmitPage(getpage, _loginuser.UserId);
        }

        /// <summary>
        /// 查询待审批分页
        /// </summary>
        /// <returns></returns>
        public async Task<ResultPaged<FormPendingDto>> GetPendingReviewPage(GetFormPendingPage getpage)
        {
            return await _formPendingRepo.GetPendingReviewPage(getpage, _loginuser.UserId);
        }

        /// <summary>
        /// 查询待审批人用户
        /// </summary>
        /// <param name="formId"></param>
        /// <returns></returns>
        public async Task<Result<List<FormPendingUserDto>>> GetFormPendingUsers(string formId)
        {
            var list = await _formPendingRepo.GetFormPendingUsers(long.Parse(formId));
            return Result<List<FormPendingUserDto>>.Ok(list);
        }

        /// <summary>
        /// 表单作废
        /// </summary>
        /// <returns></returns>
        public async Task<Result<int>> VoidedForm(string formId)
        {
            var count = await _db.ExecuteInTranAsync(async () =>
            {
                FormActionDeniedReason denied = await _formChecker.CheckVoided(long.Parse(formId));
                if (denied != FormActionDeniedReason.None)
                {
                    throw new BusinessException(_localization.ReturnMsg($"{_this}{FormActionDeniedKeys.Voided(denied)}"));
                }

                var voidedCount = await _formReviewAction.VoidForm(long.Parse(formId), _loginuser.UserId);
                if (voidedCount < 1)
                {
                    // 状态已被改动：回滚，不能先提交再报错
                    throw new BusinessException(_localization.ReturnMsg($"{_this}VoidedFailed"));
                }

                return voidedCount;
            });

            return Result<int>.Ok(count, _localization.ReturnMsg($"{_this}VoidedSuccess"));
        }
    }
}
