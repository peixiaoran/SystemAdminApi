using Microsoft.AspNetCore.RateLimiting;
﻿using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemAuth.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemAuth.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemAuth.Queries;
using SystemAdmin.Service.SystemBasicMgmt.SystemAuth;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemAuth
{
    /// <summary>
    /// 用户认证接口
    /// </summary>
    [Route("api/SystemBasicMgmt/SystemAuth/[controller]/[action]")]
    [ApiController]
    public class SysUserOperate : ControllerBase
    {
        private readonly SysUserOperateService _sysUserOperateService;

        public SysUserOperate(SysUserOperateService sysUserOperateService)
        {
            _sysUserOperateService = sysUserOperateService;
        }

        [HttpPost]
        [Tags("系统基础管理-Auth")]
        [EndpointSummary("[身份验证] 登录")]
        [AllowAnonymous]
        [EnableRateLimiting("Login")]
        public Task<Result<SysUserLoginReturnDto>> UserLogin([FromBody] UserLogin login)
            => _sysUserOperateService.UserLogin(Response, login);

        [HttpPost]
        [Tags("系统基础管理-Auth")]
        [EndpointSummary("[身份验证] 解锁-发送验证码")]
        [AllowAnonymous]
        [EnableRateLimiting("Unlock")]
        public Task<Result<string>> UnLockSendCode([FromForm] string userNo)
            => _sysUserOperateService.UnLockSendCode(userNo);

        [HttpPost]
        [Tags("系统基础管理-Auth")]
        [EndpointSummary("[身份验证] 账号解锁")]
        [AllowAnonymous]
        [EnableRateLimiting("Unlock")]
        public Task<Result<int>> UserUnlock([FromBody] UserUnlock unlock)
            => _sysUserOperateService.UserUnLock(unlock);

        [HttpPost]
        [Tags("系统基础管理-Auth")]
        [EndpointSummary("[身份验证] 登出")]
        public Task<Result<int>> UserLogOut()
            => _sysUserOperateService.UserLogOut();

        [HttpPost]
        [Tags("系统基础管理-Auth")]
        [EndpointSummary("[身份验证] 刷新Token")]
        [AllowAnonymous]
        public Task<Result<int>> RefreshToken()
            => _sysUserOperateService.RefreshAccessToken();
    }
}
