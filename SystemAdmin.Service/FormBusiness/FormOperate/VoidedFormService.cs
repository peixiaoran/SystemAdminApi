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
    public class VoidedFormService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<VoidedFormService> _logger;
        private readonly VoidedFormRepository _voidedFormRepo;
        private readonly FormPermissionChecker _formChecker;
        private readonly LocalizationService _localization;
        private readonly SqlSugarScope _db;
        private readonly string _this = "FormBusiness.FormOperate.FormPending";

        public VoidedFormService(CurrentUser loginuser, ILogger<VoidedFormService> logger, VoidedFormRepository voidedFormRepo, FormPermissionChecker formChecker, LocalizationService localization, SqlSugarScope db)
        {
            _loginuser = loginuser;
            _logger = logger;
            _voidedFormRepo = voidedFormRepo;
            _formChecker = formChecker;
            _localization = localization;
            _db = db;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            try
            {
                var drop = await _voidedFormRepo.GetFormGroupDrop();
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
                var drop = await _voidedFormRepo.GetFormTypeDrop(long.Parse(formGroupId));
                return Result<List<FormTypeDropDto>>.Ok(drop);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return Result<List<FormTypeDropDto>>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 查询已作废分页
        /// </summary>
        /// <returns></returns>
        public async Task<ResultPaged<VoidedFormDto>> GetVoidedFormsPage(GetVoidedFormPage getpage)
        {
            try
            {
                return await _voidedFormRepo.GetVoidedFormsPage(getpage, _loginuser.UserId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return ResultPaged<VoidedFormDto>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 删除表单
        /// </summary>
        /// <param name="formId"></param>
        /// <returns></returns>
        public async Task<Result<bool>> DeleteForm(string formId)
        {
            try
            {
                // 只能删除本人提交、且已作废的单据
                await _db.BeginTranAsync();

                FormActionDeniedReason denied = await _formChecker.CheckDeleteVoided(long.Parse(formId));
                if (denied != FormActionDeniedReason.None)
                {
                    await _db.RollbackTranAsync();
                    return Result<bool>.Failure(400, _localization.ReturnMsg($"{_this}{FormActionDeniedKeys.DeleteVoided(denied)}"));
                }

                await _voidedFormRepo.DeleteForm(long.Parse(formId));
                await _db.CommitTranAsync();
                return Result<bool>.Ok(true);
            }
            catch (Exception ex)
            {
                await _db.RollbackTranAsync();
                _logger.LogError(ex, ex.Message);
                return Result<bool>.Failure(500, ex.Message);
            }
        }
    }
}
