using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormOperate.Dto;
using SystemAdmin.Model.FormBusiness.FormOperate.Queries;
using SystemAdmin.Repository.FormBusiness.FormOperate;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Service.FormBusiness.FormOperate
{
    public class ApplyHistoryService

    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<FormPendingService> _logger;
        private readonly SqlSugarScope _db;
        private readonly FormPermissionChecker _formChecker;
        private readonly FormReviewAction _formReviewAction;
        private readonly ApplyHistoryRepository _applyHistoryRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "FormBusiness.FormOperate.FormPending";

        public ApplyHistoryService(CurrentUser loginuser, ILogger<FormPendingService> logger, SqlSugarScope db, FormPermissionChecker formChecker, FormReviewAction formReviewAction, ApplyHistoryRepository applyHistoryRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _formChecker = formChecker;
            _formReviewAction = formReviewAction;
            _applyHistoryRepo = applyHistoryRepo;
            _localization = localization;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            try
            {
                var drop = await _applyHistoryRepo.GetFormGroupDrop();
                return Result<List<FormGroupDropDto>>.Ok(drop);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return Result<List<FormGroupDropDto>>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 表单类别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop(string formGroupId)
        {
            try
            {
                var drop = await _applyHistoryRepo.GetFormTypeDrop(long.Parse(formGroupId));
                return Result<List<FormTypeDropDto>>.Ok(drop);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return Result<List<FormTypeDropDto>>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 查询申请记录分页
        /// </summary>
        /// <returns></returns>
        public async Task<ResultPaged<FormHistoryDto>> GetApplyHistoryPage(GetApplyHistoryPage getpage)
        {
            try
            {
                return await _applyHistoryRepo.GetApplyHistoryPage(getpage, _loginuser.UserId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return ResultPaged<FormHistoryDto>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 查询待审批人用户
        /// </summary>
        /// <param name="formId"></param>
        /// <returns></returns>
        public async Task<Result<List<FormPendingUserDto>>> GetFormPendingUsers(string formId)
        {
            try
            {
                var list = await _applyHistoryRepo.GetFormPendingUsers(long.Parse(formId));
                return Result<List<FormPendingUserDto>>.Ok(list);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return Result<List<FormPendingUserDto>>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 表单撤回
        /// </summary>
        /// <returns></returns>
        public async Task<Result<int>> WithdrawForm(string formId)
        {
            try
            {
                await _db.BeginTranAsync();

                FormActionDeniedReason denied = await _formChecker.CheckWithdraw(long.Parse(formId));
                if (denied != FormActionDeniedReason.None)
                {
                    await _db.RollbackTranAsync();
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}{FormActionDeniedKeys.Withdraw(denied)}"));
                }


                var stepInfo = await _applyHistoryRepo.GetStartStepInfo(long.Parse(formId));
                await _applyHistoryRepo.WithdrawPendingSubmit(long.Parse(formId), stepInfo.StepId);
                var withCount = await _applyHistoryRepo.WithdrawForm(long.Parse(formId), stepInfo.StepId, _loginuser.UserId);
                if (withCount < 1)
                {
                    // 状态已被改动：回滚后返回失败，不能先提交再报错
                    await _db.RollbackTranAsync();
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}WithdrawFailed"));
                }

                var selfAppointments = await _formReviewAction.GetStepReviewUser(long.Parse(formId), stepInfo, _loginuser.UserId);
                var reacordsCount = await _formReviewAction.InsertReviewRecords(long.Parse(formId), stepInfo.StepId, ReviewResult.Withdraw, null, selfAppointments, "", ReviewType.Manual, _loginuser.UserId);
                await _db.CommitTranAsync();

                return Result<int>.Ok(withCount, _localization.ReturnMsg($"{_this}WithdrawSuccess"));
            }
            catch (Exception ex)
            {
                await _db.RollbackTranAsync();
                _logger.LogError(ex, ex.Message);
                return Result<int>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 表单撤回并作废
        /// </summary>
        /// <returns></returns>
        public async Task<Result<int>> WithdrawAndVoidForm(string formId)
        {
            try
            {
                await _db.BeginTranAsync();

                FormActionDeniedReason denied = await _formChecker.CheckWithdrawAndVoid(long.Parse(formId));
                if (denied != FormActionDeniedReason.None)
                {
                    await _db.RollbackTranAsync();
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}{FormActionDeniedKeys.WithdrawAndVoid(denied)}"));
                }

                var stepInfo = await _applyHistoryRepo.GetStartStepInfo(long.Parse(formId));
                var count = await _formReviewAction.VoidForm(long.Parse(formId), _loginuser.UserId);
                if (count < 1)
                {
                    // 状态已被改动：回滚后返回失败，不能先提交再报错
                    await _db.RollbackTranAsync();
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}WithdrawAndVoidFailed"));
                }

                // 保留撤回记录，与单独撤回同口径（审批记录以撤回为分界）
                var selfAppointments = await _formReviewAction.GetStepReviewUser(long.Parse(formId), stepInfo, _loginuser.UserId);
                await _formReviewAction.InsertReviewRecords(long.Parse(formId), stepInfo.StepId, ReviewResult.Withdraw, null, selfAppointments, "", ReviewType.Manual, _loginuser.UserId);

                await _db.CommitTranAsync();
                return Result<int>.Ok(count, _localization.ReturnMsg($"{_this}WithdrawAndVoidSuccess"));
            }
            catch (Exception ex)
            {
                await _db.RollbackTranAsync();
                _logger.LogError(ex, ex.Message);
                return Result<int>.Failure(500, ex.Message);
            }
        }
    }
}
