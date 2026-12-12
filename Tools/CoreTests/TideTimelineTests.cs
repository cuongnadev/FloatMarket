using GheGame.Core;
using GheGame.Game.UI;
using NUnit.Framework;

namespace GheGame.CoreTests
{
    [TestFixture]
    public class TideTimelineTests
    {
        [TestCase(4, 2)]
        [TestCase(6, 2)]
        [TestCase(6, 3)]
        public void IdleState_ParksAtEndOfTickZero_WithOnlyFirstSegmentFilled(int period, int high)
        {
            TideTimelineState state = TideTimelineMath.Evaluate(period, high, 0, 0f, isIdle: true);

            Assert.IsTrue(state.IsIdle);
            Assert.AreEqual(period, state.Period);
            Assert.AreEqual(high, state.HighTicks);
            Assert.AreEqual(0, state.ActiveSegmentIndex);
            Assert.AreEqual(1f, state.ActiveSegmentFill, 1e-5f);
            Assert.AreEqual(1f, state.CyclePosition, 1e-5f);
            Assert.AreEqual(1f / period, state.NormalizedPosition, 1e-5f);
            Assert.AreEqual(Simulation.IsHighTide(0, period, high), state.IsHighTide);

            Assert.AreEqual(1f, TideTimelineMath.GetSegmentFill(in state, 0), 1e-5f);
            for (int i = 1; i < period; i++)
            {
                Assert.AreEqual(0f, TideTimelineMath.GetSegmentFill(in state, i), 1e-5f);
            }
        }

        [TestCase(4, 2)]
        [TestCase(6, 2)]
        [TestCase(6, 3)]
        [TestCase(5, 1)]
        [TestCase(8, 5)]
        public void Evaluate_MatchesSimulationIsHighTide_AcrossAllTicks(int period, int high)
        {
            for (int tick = 1; tick <= 64; tick++)
            {
                TideTimelineState state = TideTimelineMath.Evaluate(period, high, tick, 0.35f, isIdle: false);
                bool expectedHigh = Simulation.IsHighTide(tick, period, high);

                Assert.AreEqual(expectedHigh, state.IsHighTide, $"Mismatch at tick={tick}, period={period}, high={high}");
                Assert.AreEqual(expectedHigh, TideTimelineMath.IsHighTideSegment(state.ActiveSegmentIndex, state.HighTicks));
            }
        }

        [Test]
        public void ContinuousSubTickProgress_AdvancesActiveSegmentAndPlayheadMonotonically()
        {
            const int period = 6;
            const int high = 2;
            const int activeTick = 2;
            float[] fracs = { 0f, 0.25f, 0.5f, 0.75f, 0.99f };
            float prevNorm = -1f;

            foreach (float f in fracs)
            {
                TideTimelineState state = TideTimelineMath.Evaluate(period, high, activeTick, f, isIdle: false);

                Assert.IsFalse(state.IsIdle);
                Assert.IsFalse(state.IsHighTide);
                Assert.AreEqual(activeTick, state.ActiveSegmentIndex);
                Assert.AreEqual(f, state.ActiveSegmentFill, 1e-5f);
                Assert.Greater(state.NormalizedPosition, prevNorm);
                prevNorm = state.NormalizedPosition;

                Assert.AreEqual(1f, TideTimelineMath.GetSegmentFill(in state, 0), 1e-5f);
                Assert.AreEqual(1f, TideTimelineMath.GetSegmentFill(in state, 1), 1e-5f);
                Assert.AreEqual(f, TideTimelineMath.GetSegmentFill(in state, 2), 1e-5f);
                Assert.AreEqual(0f, TideTimelineMath.GetSegmentFill(in state, 3), 1e-5f);
                Assert.AreEqual(0f, TideTimelineMath.GetSegmentFill(in state, 4), 1e-5f);
                Assert.AreEqual(0f, TideTimelineMath.GetSegmentFill(in state, 5), 1e-5f);
            }
        }

        [Test]
        public void FinalTickCompletion_DoesNotWrapPrematurely()
        {
            TideTimelineState state = TideTimelineMath.Evaluate(period: 4, high: 2, activeTick: 3, subTickProgress: 1f, isIdle: false);

            Assert.IsFalse(state.IsHighTide);
            Assert.AreEqual(3, state.ActiveSegmentIndex);
            Assert.AreEqual(4f, state.CyclePosition, 1e-5f);
            Assert.AreEqual(1f, state.NormalizedPosition, 1e-5f);
            Assert.AreEqual(1f, TideTimelineMath.GetSegmentFill(in state, 3), 1e-5f);
        }

        [Test]
        public void Evaluate_ClampsOutOfRangeInputsGracefully()
        {
            TideTimelineState state = TideTimelineMath.Evaluate(period: 0, high: 5, activeTick: -1, subTickProgress: 2.5f, isIdle: false);

            Assert.AreEqual(1, state.Period);
            Assert.AreEqual(1, state.HighTicks);
            Assert.AreEqual(0, state.ActiveSegmentIndex);
            Assert.AreEqual(1f, state.ActiveSegmentFill, 1e-5f);
            Assert.AreEqual(1f, state.NormalizedPosition, 1e-5f);
            Assert.IsTrue(state.IsHighTide);

            TideTimelineState zeroHigh = TideTimelineMath.Evaluate(period: 4, high: -3, activeTick: 1, subTickProgress: -0.5f, isIdle: false);
            Assert.AreEqual(0, zeroHigh.HighTicks);
            Assert.IsFalse(zeroHigh.IsHighTide);
            Assert.AreEqual(0f, zeroHigh.ActiveSegmentFill, 1e-5f);
            Assert.AreEqual(0f, TideTimelineMath.GetSegmentFill(in zeroHigh, -1), 1e-5f);
            Assert.AreEqual(0f, TideTimelineMath.GetSegmentFill(in zeroHigh, 99), 1e-5f);
        }
    }
}
