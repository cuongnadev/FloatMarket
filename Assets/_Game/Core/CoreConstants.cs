namespace GheGame.Core
{
    /// <summary>
    /// Standard constants for the simulation core to avoid scattered magic numbers.
    /// </summary>
    public static class CoreConstants
    {
        /// <summary>Number of ticks a boat waits after entering an anchored tile.</summary>
        public const int AnchorWaitTicks = 2;

        /// <summary>Number of ticks the first boat waits when clearing a Water Hyacinth cluster.</summary>
        public const int HyacinthSlowTicks = 1;

        /// <summary>Maximum extra tiles a Swift Current can push a boat within a single tick.</summary>
        public const int CurrentMaxExtraSteps = 1;

        /// <summary>Maximum number of Bell/Gate channels reserved for Chapter 2.</summary>
        public const int MaxGateChannels = 2;

        /// <summary>Default maximum tick limit before a level times out.</summary>
        public const int DefaultMaxTicks = 64;

        /// <summary>Maximum number of boats supported per level.</summary>
        public const int MaxBoats = 3;
    }
}
