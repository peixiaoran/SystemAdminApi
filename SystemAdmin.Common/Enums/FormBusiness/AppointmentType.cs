using SystemAdmin.Common.Utilities;

namespace SystemAdmin.Common.Enums.FormBusiness
{
    /// <summary>
    /// 审批身份
    /// </summary>
    public enum AppointmentType
    {
        /// <summary>
        /// 实
        /// </summary>
        Actual = 1,

        /// <summary>
        /// 兼
        /// </summary>
        Concurrent = 2,

        /// <summary>
        /// 代
        /// </summary>
        Agent = 3,

        /// <summary>
        /// 兼 - 代
        /// </summary>
        ConcurrentAgent = 4,

        /// <summary>
        /// 自动指派 - 实
        /// </summary>
        AutoActual = 5,

        /// <summary>
        /// 自动指派 - 兼
        /// </summary>
        AutoConcurrent = 6,

        /// <summary>
        /// 自动指派 - 代
        /// </summary>
        AutoAgent = 7,

        /// <summary>
        /// 自动指派 - 兼 - 代
        /// </summary>
        AutoConcurrentAgent = 8,
    }

    /// <summary>
    /// 审批身份转换：实/兼与代理身份互转
    /// </summary>
    public static class AppointmentTypeExtensions
    {
        /// <summary>
        /// 实/兼转代理身份
        /// </summary>
        public static string ToAgentAppointment(this string appointmentType) => appointmentType switch
        {
            var c when c == AppointmentType.Actual.ToEnumString() => AppointmentType.Agent.ToEnumString(),
            var c when c == AppointmentType.Concurrent.ToEnumString() => AppointmentType.ConcurrentAgent.ToEnumString(),
            var c when c == AppointmentType.AutoActual.ToEnumString() => AppointmentType.AutoAgent.ToEnumString(),
            var c when c == AppointmentType.AutoConcurrent.ToEnumString() => AppointmentType.AutoConcurrentAgent.ToEnumString(),
            _ => appointmentType,
        };

        /// <summary>
        /// 代理身份还原实/兼身份
        /// </summary>
        public static string ToActualAppointment(this string appointmentType) => appointmentType switch
        {
            var c when c == AppointmentType.Agent.ToEnumString() => AppointmentType.Actual.ToEnumString(),
            var c when c == AppointmentType.ConcurrentAgent.ToEnumString() => AppointmentType.Concurrent.ToEnumString(),
            var c when c == AppointmentType.AutoAgent.ToEnumString() => AppointmentType.AutoActual.ToEnumString(),
            var c when c == AppointmentType.AutoConcurrentAgent.ToEnumString() => AppointmentType.AutoConcurrent.ToEnumString(),
            _ => appointmentType,
        };
    }
}
