using ChilliCoreTemplate.Service;
using ChilliSource.Cloud.Core.Distributed;
using System;
using System.Threading;
using Xunit;

namespace ChilliCoreTemplate.Tests
{
    /// <summary>
    /// TaskTimer decides how often distributed tasks tell the manager they are alive. Signalling on every checkpoint
    /// is needless round trips; signalling too rarely gets the task cancelled. The rules are pinned here.
    /// </summary>
    public class TaskTimerTests
    {
        private class FakeExecutionInfo : ITaskExecutionInfoAsync
        {
            public int SignalCount { get; private set; }
            public bool IsCancellationRequested { get; set; }
            public CancellationToken CancellationToken => CancellationToken.None;

            public void SendAliveSignal()
            {
                SignalCount++;
            }
        }

        [Fact]
        public void CheckpointsWithinTheThrottleDoNotSignal()
        {
            var info = new FakeExecutionInfo();
            var timer = new TaskTimer("test", signalThrottle: TimeSpan.FromMinutes(5), stepThreshold: TimeSpan.Zero);

            for (var i = 0; i < 50; i++)
            {
                Assert.False(timer.Cancelled(info, $"step {i}"));
            }

            Assert.Equal(0, info.SignalCount);
            Assert.Equal(0, timer.AliveSignalCount);

            //Throttling the signal must not cost us the measurements.
            Assert.Equal(50, timer.Timings.Count);
        }

        [Fact]
        public void EveryCheckpointSignalsWhenTheThrottleIsOff()
        {
            var info = new FakeExecutionInfo();
            var timer = new TaskTimer("test", signalThrottle: TimeSpan.Zero);

            for (var i = 0; i < 10; i++)
            {
                timer.Cancelled(info, $"step {i}");
            }

            Assert.Equal(10, info.SignalCount);
            Assert.Equal(10, timer.AliveSignalCount);
        }

        [Fact]
        public void SignalResumesOnceTheThrottleHasPassed()
        {
            var info = new FakeExecutionInfo();
            var timer = new TaskTimer("test", signalThrottle: TimeSpan.FromMilliseconds(100));

            timer.Cancelled(info, "immediate");
            Assert.Equal(0, info.SignalCount);

            Thread.Sleep(150);

            timer.Cancelled(info, "after the throttle");
            Assert.Equal(1, info.SignalCount);
        }

        [Fact]
        public void CancellationIsReadEvenWhileThrottled()
        {
            var info = new FakeExecutionInfo();
            var timer = new TaskTimer("test", signalThrottle: TimeSpan.FromMinutes(5));

            Assert.False(timer.Cancelled(info, "before"));

            info.IsCancellationRequested = true;

            //The manager cancelled us; a throttled checkpoint must still notice and stop the task.
            Assert.True(timer.Cancelled(info, "after"));
            Assert.Equal(0, info.SignalCount);
        }

        [Fact]
        public void GapIsMeasuredFromTheLastSignalNotTheLastCheckpoint()
        {
            var info = new FakeExecutionInfo();
            var timer = new TaskTimer("test", signalThrottle: TimeSpan.FromMinutes(5));

            Thread.Sleep(50);
            timer.Cancelled(info, "first");
            Thread.Sleep(50);
            timer.Cancelled(info, "second");

            //No signal was sent, so the gap keeps accumulating across both checkpoints rather than resetting.
            Assert.True(timer.MaxSignalGapMs >= 100, $"expected the gap to span both checkpoints, was {timer.MaxSignalGapMs} ms");
            Assert.Equal("second", timer.MaxSignalGapStep);
        }

        [Fact]
        public void NullExecutionInfoStillRecordsTimings()
        {
            var timer = new TaskTimer("test", stepThreshold: TimeSpan.Zero);

            Assert.False(timer.Cancelled(null, "interactive call"));
            Assert.Single(timer.Timings);
            Assert.Equal(0, timer.AliveSignalCount);
        }

        [Fact]
        public void StepsUnderTheThresholdCarryTheirTimeIntoTheNextListedStep()
        {
            //A checkpoint per item must not flood the summary, but the time those items took still counts.
            var timer = new TaskTimer("test", stepThreshold: TimeSpan.FromMilliseconds(40));

            for (var i = 0; i < 20; i++)
            {
                timer.Step($"quick {i}");
            }
            Thread.Sleep(60);
            timer.Step("slow");
            timer.Step("trailing");

            var slow = Assert.Single(timer.Timings);
            Assert.Equal("slow", slow.Step);
            Assert.Equal(21, slow.Checkpoints);
            Assert.True(slow.Ms >= 60, $"expected the carried time to be included, was {slow.Ms} ms");
            Assert.Equal(22, timer.StepCount);
            Assert.Equal(1, timer.UnlistedSteps);
        }

        [Fact]
        public void AQuickRunIsNotWorthReporting()
        {
            //Most task methods find nothing to do and return in milliseconds. Those are summarised at Debug.
            var timer = new TaskTimer("test");

            timer.Step("did nothing");

            Assert.False(timer.WorthReporting);
        }

        [Fact]
        public void ARunPastTheThresholdIsReported()
        {
            var timer = new TaskTimer("test", reportThreshold: TimeSpan.FromMilliseconds(50));

            Thread.Sleep(80);
            timer.Step("slow");

            Assert.True(timer.WorthReporting);
        }

        [Fact]
        public void AnOverrunIsReportedHoweverItWasTimed()
        {
            var info = new FakeExecutionInfo();

            //A one millisecond cycle makes any checkpoint an overrun; the threshold must not suppress it.
            var timer = new TaskTimer("test", aliveCycle: TimeSpan.FromMilliseconds(1), signalThrottle: TimeSpan.FromMinutes(5),
                reportThreshold: TimeSpan.FromHours(1));

            Thread.Sleep(20);
            timer.Cancelled(info, "late");

            Assert.True(timer.Overran);
            Assert.True(timer.WorthReporting);
        }
    }
}
