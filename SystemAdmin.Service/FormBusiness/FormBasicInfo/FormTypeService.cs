using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Commands;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Dto;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Queries;
using SystemAdmin.Repository.FormBusiness.FormBasicInfo;

namespace SystemAdmin.Service.FormBusiness.FormBasicInfo
{
    public class FormTypeService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<FormTypeService> _logger;
        private readonly SqlSugarScope _db;
        private readonly FormTypeRepository _formTypeRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "FormBusiness.FormBasicInfo.FormType";

        public FormTypeService(CurrentUser loginuser, ILogger<FormTypeService> logger, SqlSugarScope db, FormTypeRepository formTypeRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _formTypeRepo = formTypeRepo;
            _localization = localization;
        }

        /// <summary>
        /// 查询表单类别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            var drop = await _formTypeRepo.GetFormGroupDrop();
            return Result<List<FormGroupDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 新增表单类别
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertFormTypeInfo(FormTypeUpsert upsert)
        {
            var entity = new FormTypeEntity()
            {
                FormTypeId = SnowFlakeSingle.Instance.NextId(),
                FormGroupId = long.Parse(upsert.FormGroupId),
                FormTypeNameCn = upsert.FormTypeNameCn,
                FormTypeNameEn = upsert.FormTypeNameEn,
                Prefix = upsert.Prefix.Trim(),
                ReviewPath = upsert.ReviewPath,
                ViewPath = upsert.ViewPath,
                SortOrder = upsert.SortOrder,
                DescriptionCn = upsert.DescriptionCn,
                DescriptionEn = upsert.DescriptionEn,
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now,
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _formTypeRepo.InsertFormTypeInfo(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));
        }

        /// <summary>
        /// 删除表单类别
        /// </summary>
        /// <param name="fromTypeId"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteFormTypeInfo(string fromTypeId)
        {
            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                // 删除表单类别
                int delFormTypeCount = await _formTypeRepo.DeleteFormTypeInfo(long.Parse(fromTypeId));
                return new { delFormTypeCount };
            });
            var delFormTypeCount = txResult.delFormTypeCount;

            return delFormTypeCount >= 1
                    ? Result<int>.Ok(delFormTypeCount, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
        }

        /// <summary>
        /// 修改表单类别
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateFormTypeInfo(FormTypeUpsert upsert)
        {
            var entity = new FormTypeEntity()
            {
                FormTypeId = long.Parse(upsert.FormTypeId),
                FormGroupId = long.Parse(upsert.FormGroupId),
                FormTypeNameCn = upsert.FormTypeNameCn,
                FormTypeNameEn = upsert.FormTypeNameEn,
                Prefix = upsert.Prefix,
                ReviewPath = upsert.ReviewPath,
                ViewPath = upsert.ViewPath,
                SortOrder = upsert.SortOrder,
                DescriptionCn = upsert.DescriptionCn,
                DescriptionEn = upsert.DescriptionEn,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now,
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _formTypeRepo.UpdateFormTypeInfo(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));
        }

        /// <summary>
        /// 查询表单类别实体
        /// </summary>
        /// <param name="fromTypeId"></param>
        /// <returns></returns>
        public async Task<Result<FormTypeDto>> GetFormTypeEntity(string fromTypeId)
        {
            var entity = await _formTypeRepo.GetFormTypeEntity(long.Parse(fromTypeId));
            return Result<FormTypeDto>.Ok(entity, "");
        }

        /// <summary>
        /// 查询表单类别分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<FormTypeDto>> GetFormTypePage(GetFormTypePage getPage)
        {
            return await _formTypeRepo.GetFormTypePage(getPage);
        }
    }
}
