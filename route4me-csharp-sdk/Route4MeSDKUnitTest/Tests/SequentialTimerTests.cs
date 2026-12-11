using System;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    public class SequentialTimerTests
    {
        [Test]
        public void ImmediateTimerRepeatsWithoutOverlappingItsCallback()
        {
            // The timer is internal. Exercise the shipped implementation without exposing a new SDK type.
            var timerType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.SequentialTimer", true);
            var completed = new TaskCompletionSource<bool>();
            var calls = 0;
            var running = 0;
            var overlapped = 0;
            Action tick = () =>
            {
                if (Interlocked.Increment(ref running) != 1) Interlocked.Exchange(ref overlapped, 1);
                var count = Interlocked.Increment(ref calls);
                Thread.Yield();
                Interlocked.Decrement(ref running);
                if (count == 32) completed.TrySetResult(true);
            };

            using ((IDisposable)Activator.CreateInstance(timerType, tick, TimeSpan.Zero))
            {
                Assert.That(completed.Task.Wait(TimeSpan.FromSeconds(10)), Is.True);
            }

            Assert.That(Volatile.Read(ref calls), Is.GreaterThanOrEqualTo(32));
            Assert.That(Volatile.Read(ref overlapped), Is.Zero);
        }

        [Test]
        public async Task ShortPositiveTimerRearmsWithoutOverlappingItsCallback()
        {
            var timerType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.SequentialTimer", true);
            var completed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var calls = 0;
            var running = 0;
            var overlapped = 0;
            Action tick = () =>
            {
                if (Interlocked.Increment(ref running) != 1) Interlocked.Exchange(ref overlapped, 1);
                var count = Interlocked.Increment(ref calls);
                Thread.Yield();
                Interlocked.Decrement(ref running);
                if (count == 8) completed.TrySetResult(true);
            };

            // Count rearmed callbacks; do not assert scheduler latency or exact elapsed time.
            using ((IDisposable)Activator.CreateInstance(timerType, tick, TimeSpan.FromMilliseconds(1)))
            {
                await completed.Task.WaitAsync(TimeSpan.FromSeconds(30));
            }

            Assert.That(Volatile.Read(ref calls), Is.GreaterThanOrEqualTo(8));
            Assert.That(Volatile.Read(ref overlapped), Is.Zero);
        }

        [Test]
        public void InfiniteTimeoutLeavesTheTimerUnarmed()
        {
            var timerType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.SequentialTimer", true);
            using (var fired = new ManualResetEventSlim())
            using ((IDisposable)Activator.CreateInstance(timerType, (Action)(() => fired.Set()), Timeout.InfiniteTimeSpan))
            {
                Assert.That(fired.Wait(TimeSpan.FromMilliseconds(100)), Is.False);
            }
        }
    }
}