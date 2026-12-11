namespace GheGame.Core
{
    /// <summary>
    /// Standard constants for the simulation core to avoid scattered magic numbers.
    /// </summary>
    public static class CoreConstants
    {
        /// <summary>Number of ticks a boat waits after entering an anchored tile.</summary>
        public const int AnchorWaitTicks = 2;

        /// <summary>Default tide cycle length in ticks.</summary>
        public const int DefaultTidePeriod = 4;

        /// <summary>Default number of High Tide ticks at the start of each cycle.</summary>
        public const int DefaultTideHigh = 2;

        /// <summary>Default maximum tick limit before a level times out.</summary>
        public const int DefaultMaxTicks = 64;

        /// <summary>Maximum number of boats supported per level.</summary>
        public const int MaxBoats = 3;
    }
}
