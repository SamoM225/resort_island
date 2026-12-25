using System;
using NUnit.Framework;
using ResortIsland.UI;

namespace ResortIsland.Tests
{
    public class FrameStatsTests
    {
        [Test]
        public void FramesPerSecond_CountsTheFramesOfTheWindow()
        {
            var stats = new FrameStats(1.0);

            for (int i = 0; i < 90; i++) stats.AddFrame(1.0 / 30.0);

            Assert.AreEqual(30.0, stats.FramesPerSecond, 0.5);
            Assert.LessOrEqual(stats.Frames, 31, "only the last second is kept");
        }

        [Test]
        public void AHitch_IsCountedAndIsTheSlowestFrame()
        {
            var stats = new FrameStats(1.0);
            for (int i = 0; i < 20; i++) stats.AddFrame(1.0 / 30.0);

            stats.AddFrame(0.12);

            Assert.AreEqual(1, stats.Hitches);
            Assert.AreEqual(0.12, stats.SlowestSeconds, 1e-9);
        }

        [Test]
        public void AnOldHitch_LeavesTheWindow()
        {
            var stats = new FrameStats(1.0);
            stats.AddFrame(0.12);

            for (int i = 0; i < 40; i++) stats.AddFrame(1.0 / 30.0);

            Assert.AreEqual(0, stats.Hitches);
            Assert.AreEqual(1.0 / 30.0, stats.SlowestSeconds, 1e-9);
        }

        [Test]
        public void Responses_KeepTheLastAndTheSlowest()
        {
            var stats = new FrameStats(1.0);
            Assert.IsNull(stats.LastResponseSeconds);

            stats.AddResponse(0.08);
            stats.AddResponse(0.3);
            stats.AddResponse(0.05);

            Assert.AreEqual(0.05, stats.LastResponseSeconds.Value, 1e-9);
            Assert.AreEqual(0.3, stats.SlowestResponseSeconds, 1e-9);
        }

        [Test]
        public void Meets_NeedsTheFrameRateAndResponsesUnder400Ms()
        {
            var stats = new FrameStats(1.0);
            for (int i = 0; i < 60; i++) stats.AddFrame(1.0 / 30.0);
            stats.AddResponse(0.1);
            Assert.IsTrue(stats.Meets(30));

            stats.AddResponse(0.45);
            Assert.IsFalse(stats.Meets(30), "a tap over 400 ms");

            var slow = new FrameStats(1.0);
            for (int i = 0; i < 60; i++) slow.AddFrame(1.0 / 20.0);
            Assert.IsFalse(slow.Meets(30), "20 fps");
        }

        [Test]
        public void Summary_ShowsTheNumbers()
        {
            var stats = new FrameStats(1.0);
            for (int i = 0; i < 30; i++) stats.AddFrame(1.0 / 30.0);
            Assert.AreEqual("30 fps · max 33 ms · 0 hitches", stats.Summary());

            stats.AddFrame(0.06);
            stats.AddResponse(0.052);
            StringAssert.StartsWith("29 fps · max 60 ms · 1 hitch · tap 52 ms (max 52)", stats.Summary());
        }

        [Test]
        public void Reset_StartsANewWindow()
        {
            var stats = new FrameStats(10.0);
            stats.AddFrame(0.2);
            stats.AddResponse(0.5);

            stats.Reset();

            Assert.AreEqual(0, stats.Frames);
            Assert.AreEqual(0, stats.Hitches);
            Assert.IsNull(stats.LastResponseSeconds);
            Assert.AreEqual(0.0, stats.SlowestResponseSeconds);
        }

        [Test]
        public void ANonPositiveWindow_IsRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FrameStats(0));
        }
    }
}
