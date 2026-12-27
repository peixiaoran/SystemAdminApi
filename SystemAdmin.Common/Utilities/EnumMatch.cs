namespace SystemAdmin.Common.Utilities
{
    /// <summary>
    /// 枚举字符串匹配工具类
    /// </summary>
    public static class EnumMatchExtensions
    {
        #region 基础解析

        /// <summary>
        /// 解析普通或 Flags 枚举字符串
        /// </summary>
        public static bool TryParseEnum<TEnum>(this string? value, out TEnum result)
            where TEnum : struct, Enum
        {
            result = default;

            if (string.IsNullOrWhiteSpace(value))
                return false;

            // Flags 枚举：支持逗号分隔
            if (IsFlagsEnum<TEnum>())
            {
                var parts = value.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                long combined = 0;

                foreach (var part in parts)
                {
                    if (!Enum.TryParse<TEnum>(part, true, out var flag))
                        return false;

                    combined |= Convert.ToInt64(flag);
                }

                result = (TEnum)Enum.ToObject(typeof(TEnum), combined);
                return true;
            }

            // 普通枚举
            return Enum.TryParse(value.Trim(), true, out result);
        }

        #endregion

        #region 普通枚举（非 Flags）

        /// <summary>
        /// 判断普通枚举是否完全匹配
        /// </summary>
        public static bool MatchEnum<TEnum>(this string? value, TEnum expected)
            where TEnum : struct, Enum
        {
            if (!value.TryParseEnum<TEnum>(out var actual))
                return false;

            return EqualityComparer<TEnum>.Default.Equals(actual, expected);
        }

        #endregion

        #region 枚举转字符串

        /// <summary>
        /// 将枚举转换为数据库存储的字符串
        /// </summary>
        public static string ToEnumString<TEnum>(this TEnum value, bool ignoreZero = true)
            where TEnum : struct, Enum
        {
            // 非 Flags 枚举，直接返回名称
            if (!IsFlagsEnum<TEnum>())
            {
                return value.ToString();
            }

            long numericValue = Convert.ToInt64(value);

            // Flags 枚举为 0 的情况
            if (numericValue == 0)
            {
                return ignoreZero ? string.Empty : value.ToString();
            }

            var names = new List<string>();

            foreach (var enumValue in Enum.GetValues(typeof(TEnum)))
            {
                var flag = (Enum)enumValue;
                long flagValue = Convert.ToInt64(flag);

                if (flagValue == 0 && ignoreZero)
                    continue;

                if ((numericValue & flagValue) == flagValue)
                {
                    names.Add(flag.ToString());
                }
            }

            return string.Join(",", names);
        }

        #endregion


        #region Flags 枚举判断

        /// <summary>
        /// 判断是否包含指定标志位
        /// </summary>
        public static bool HasFlagValue<TEnum>(this string? value, TEnum flag)
            where TEnum : struct, Enum
        {
            EnsureFlagsEnum<TEnum>();

            if (!value.TryParseEnum<TEnum>(out var actual))
                return false;

            var a = Convert.ToInt64(actual);
            var f = Convert.ToInt64(flag);

            return (a & f) != 0;
        }

        /// <summary>
        /// 判断是否包含全部指定标志位
        /// </summary>
        public static bool HasAllFlagValues<TEnum>(this string? value, TEnum flags)
            where TEnum : struct, Enum
        {
            EnsureFlagsEnum<TEnum>();

            if (!value.TryParseEnum<TEnum>(out var actual))
                return false;

            var a = Convert.ToInt64(actual);
            var f = Convert.ToInt64(flags);

            return (a & f) == f;
        }

        /// <summary>
        /// 判断是否包含任一指定标志位
        /// </summary>
        public static bool HasAnyFlagValue<TEnum>(this string? value, TEnum flags)
            where TEnum : struct, Enum
        {
            EnsureFlagsEnum<TEnum>();

            if (!value.TryParseEnum<TEnum>(out var actual))
                return false;

            var a = Convert.ToInt64(actual);
            var f = Convert.ToInt64(flags);

            return (a & f) != 0;
        }

        /// <summary>
        /// 判断标志位是否完全一致
        /// </summary>
        public static bool ExactFlagMatch<TEnum>(this string? value, TEnum flags)
            where TEnum : struct, Enum
        {
            EnsureFlagsEnum<TEnum>();

            if (!value.TryParseEnum<TEnum>(out var actual))
                return false;

            return Convert.ToInt64(actual) == Convert.ToInt64(flags);
        }

        #endregion

        #region 私有辅助方法

        private static bool IsFlagsEnum<TEnum>()
            where TEnum : struct, Enum
        {
            return typeof(TEnum).IsDefined(typeof(FlagsAttribute), false);
        }

        private static void EnsureFlagsEnum<TEnum>()
            where TEnum : struct, Enum
        {
            if (!IsFlagsEnum<TEnum>())
                throw new InvalidOperationException(
                    $"{typeof(TEnum).Name} 不是 [Flags] 枚举，请使用 MatchEnum 方法");
        }

        #endregion
    }
}
