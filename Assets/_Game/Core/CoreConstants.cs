namespace GheGame.Core
{
    /// <summary>
    /// Các hằng số chuẩn của lõi mô phỏng (tránh dùng số ma thuật rải rác).
    /// </summary>
    public static class CoreConstants
    {
        /// <summary>Số tick ghe đứng chờ khi bước vào ô có neo.</summary>
        public const int AnchorWaitTicks = 2;

        /// <summary>Chu kỳ con nước mặc định (số tick một chu kỳ).</summary>
        public const int DefaultTidePeriod = 4;

        /// <summary>Số tick nước lớn ở đầu mỗi chu kỳ mặc định.</summary>
        public const int DefaultTideHigh = 2;

        /// <summary>Giới hạn tick mặc định trước khi báo Timeout.</summary>
        public const int DefaultMaxTicks = 64;

        /// <summary>Số ghe tối đa cho phép trong một level (Vertical Slice).</summary>
        public const int MaxBoats = 3;
    }
}
