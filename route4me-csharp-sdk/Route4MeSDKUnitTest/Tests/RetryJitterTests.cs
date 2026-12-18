using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Polly;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RetryJitterTests
    {
        private int _previousRetryCount;
        private TimeSpan _previousDelay;
        private Action<Exception, TimeSpan, int, Context> _previousOnRetry;

        [SetUp]
        public void SaveRetrySettings()
        {
            _previousRetryCount = Route4MeConfig.RetryCount;
            _previousDelay = Route4MeConfig.RetryInitialDelay;
            _previousOnRetry = Route4MeConfig.OnRetry;
            Route4MeConfig.RetryCount = 2;
            Route4MeConfig.RetryInitialDelay = TimeSpan.FromMilliseconds(10);
        }

        [TearDown]
        public void RestoreRetrySettings()
        {
            Route4MeConfig.RetryCount = _previousRetryCount;
            Route4MeConfig.RetryInitialDelay = _previousDelay;
            Route4MeConfig.OnRetry = _previousOnRetry;
        }

        [TestCase(false, "429")]
        [TestCase(true, "429")]
        [TestCase(false, "503")]
        [TestCase(true, "503")]
        [TestCase(false, "http-exception")]
        [TestCase(true, "http-exception")]
        [TestCase(false, "canceled")]
        [TestCase(true, "canceled")]
        public async Task RetryDelaysAndCallbacksPreserveTheirContract(bool useAsync, string failureKind)
        {
            var context = new Context("offline-retry");
            var callbacks = new List<int>();
            Exception failure = failureKind == "http-exception" ? new HttpRequestException("offline failure")
                : failureKind == "canceled" ? new TaskCanceledException("offline cancellation") : null;
            Route4MeConfig.OnRetry = (exception, delay, attempt, callbackContext) =>
            {
                Assert.That(exception, Is.SameAs(failure));
                Assert.That(callbackContext, Is.SameAs(context));
                AssertDelayBounds(delay, attempt);
                callbacks.Add(attempt);
            };
            var calls = 0;
            using (var response = await ExecutePolicy(useAsync, () =>
            {
                calls++;
                if (calls <= 2)
                {
                    if (failure != null) throw failure;
                    return new HttpResponseMessage((HttpStatusCode)int.Parse(failureKind));
                }

                return new HttpResponseMessage(HttpStatusCode.OK);
            }, context))
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(calls, Is.EqualTo(3));
                Assert.That(callbacks, Is.EqualTo(new[] { 1, 2 }));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task BothPoliciesWaitForExclusiveAccessToTheSharedGenerator(bool useAsync)
        {
            Route4MeConfig.RetryInitialDelay = TimeSpan.Zero;
            var policyType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.Resilience.HttpResiliencePolicy");
            var generator = policyType.GetField("_jitterer", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            using (var firstAttempt = new ManualResetEventSlim())
            using (var retryCallback = new ManualResetEventSlim())
            {
                Route4MeConfig.OnRetry = (exception, delay, attempt, context) => retryCallback.Set();
                Task<HttpResponseMessage> execution;
                bool started;
                bool calculatedWhileLocked;
                var calls = 0;
                lock (generator)
                {
                    execution = Task.Run(() => ExecutePolicy(useAsync, () =>
                    {
                        if (Interlocked.Increment(ref calls) == 1)
                        {
                            firstAttempt.Set();
                            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                        }

                        return new HttpResponseMessage(HttpStatusCode.OK);
                    }, new Context("exclusive-generator")));
                    started = firstAttempt.Wait(TimeSpan.FromSeconds(10));
                    calculatedWhileLocked = retryCallback.Wait(TimeSpan.FromMilliseconds(250));
                }

                // Release the monitor before awaiting, including when an assertion fails.
                using (var response = await execution)
                {
                    Assert.That(started, Is.True);
                    Assert.That(calculatedWhileLocked, Is.False);
                    Assert.That(retryCallback.IsSet, Is.True);
                    Assert.That(calls, Is.EqualTo(2));
                    Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                }
            }
        }

        [Test]
        public async Task ConcurrentSyncAndAsyncRetriesKeepTheirBoundsAndCallbacks()
        {
            Route4MeConfig.RetryInitialDelay = TimeSpan.FromMilliseconds(1);
            var callbacks = new ConcurrentBag<string>();
            Route4MeConfig.OnRetry = (exception, delay, attempt, context) =>
            {
                Assert.That(exception, Is.Null);
                Assert.That(attempt, Is.EqualTo(1));
                AssertDelayBounds(delay, attempt);
                callbacks.Add(context.OperationKey);
            };
            var operations = Enumerable.Range(0, 32).Select(index => Task.Run(async () =>
            {
                var calls = 0;
                using (var response = await ExecutePolicy(index % 2 == 0, () =>
                    new HttpResponseMessage(++calls == 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK),
                    new Context("operation-" + index)))
                {
                    Assert.That(calls, Is.EqualTo(2));
                    Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                }
            }));

            await Task.WhenAll(operations);
            Assert.That(callbacks.Count, Is.EqualTo(32));
            Assert.That(callbacks.Distinct().Count(), Is.EqualTo(32));
        }

        private static void AssertDelayBounds(TimeSpan delay, int attempt)
        {
            var nominalMilliseconds = Route4MeConfig.RetryInitialDelay.TotalMilliseconds * Math.Pow(2, attempt - 1);
            Assert.That(delay.TotalMilliseconds, Is.GreaterThanOrEqualTo(nominalMilliseconds * 0.8 - 0.0001));
            Assert.That(delay.TotalMilliseconds, Is.LessThanOrEqualTo(nominalMilliseconds * 1.2 + 0.0001));
        }

        private static async Task<HttpResponseMessage> ExecutePolicy(bool useAsync,
            Func<HttpResponseMessage> operation, Context context)
        {
            // Fresh retry-only policies avoid changing the globally cached policies or circuit breakers.
            var policyType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.Resilience.HttpResiliencePolicy");
            var factory = policyType.GetMethod(useAsync ? "CreateAsyncRetryPolicy" : "CreateSyncRetryPolicy",
                BindingFlags.Static | BindingFlags.NonPublic);
            if (useAsync)
            {
                var policy = (IAsyncPolicy<HttpResponseMessage>)factory.Invoke(null, null);
                return await policy.ExecuteAsync(_ => Task.FromResult(operation()), context);
            }

            var syncPolicy = (ISyncPolicy<HttpResponseMessage>)factory.Invoke(null, null);
            return syncPolicy.Execute(_ => operation(), context);
        }
    }
}