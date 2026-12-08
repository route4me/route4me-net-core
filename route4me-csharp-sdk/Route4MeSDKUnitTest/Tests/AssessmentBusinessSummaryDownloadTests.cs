using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class AssessmentBusinessSummaryDownloadTests
    {
        private Func<HttpMessageHandler> previousFactory;
        private AssessmentRecordingHandler handler;

        [SetUp]
        public void SetUp()
        {
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            handler = new AssessmentRecordingHandler();
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
        }

        [TestCase(false, AssessmentReportFormat.Csv, "csv")]
        [TestCase(true, AssessmentReportFormat.Xls, "xls")]
        [TestCase(true, AssessmentReportFormat.Pdf, "pdf")]
        public async Task CopiesExactBytesToCurrentPosition(bool asyncCall, AssessmentReportFormat format, string expectedFormat)
        {
            var source = new MemoryStream(new byte[] { 0, 255, 13, 10, 128, 1 });
            var content = new StreamingOnlyContent(source);
            handler.ResponseContent = content;
            using (var manager = new AssessmentAnalysisManager("synthetic-key"))
            using (var destination = new MemoryStream())
            {
                destination.WriteByte(42);
                if (asyncCall)
                    await manager.DownloadBusinessSummaryAsync(4000000000L, 3100000000L, 3200000000L, format, destination);
                else
                    manager.DownloadBusinessSummary(4000000000L, 3100000000L, 3200000000L, format, destination);

                destination.WriteByte(43);
                Assert.That(destination.ToArray(), Is.EqualTo(new byte[] { 42, 0, 255, 13, 10, 128, 1, 43 }));
            }

            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo("https://oa.route4me.com/api/v1/analysis/download/report"
                + "?member_id=4000000000&from_ts=3100000000&trim_ts=3200000000&format=" + expectedFormat));
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(handler.ApiKey, Is.EqualTo("synthetic-key"));
            Assert.That(handler.Accept, Is.EqualTo(new[] { "*/*" }));
            Assert.That(handler.Calls, Is.EqualTo(1));
            Assert.That(content.Disposed, Is.True);
            Assert.That(source.CanRead, Is.False);
        }

        [Test]
        public void FollowingMonitoringReadStillRequestsJson()
        {
            handler.ResponseContent = new ByteArrayContent(new byte[0]);
            using (var manager = new AssessmentAnalysisManager("synthetic-key"))
            using (var destination = new MemoryStream())
            {
                manager.DownloadBusinessSummary(7, 0, 1, AssessmentReportFormat.Csv, destination);
                Assert.That(destination.Length, Is.Zero);
                handler.ResponseContent = null;
                manager.GetAnalysisMonitoring(0, 1, 0, 1);
                Assert.That(handler.Accept, Is.EqualTo(new[] { "application/json" }));
                Assert.That(handler.ApiKey, Is.EqualTo("synthetic-key"));
            }
        }

        [TestCase(HttpStatusCode.Redirect)]
        [TestCase(HttpStatusCode.Forbidden)]
        public void RejectsUnsuccessfulResponsesWithoutCopying(HttpStatusCode status)
        {
            var source = new MemoryStream(new byte[] { 1, 2, 3 });
            handler.ResponseContent = new StreamContent(source);
            handler.Status = status;
            using (var manager = new AssessmentAnalysisManager("synthetic-key"))
            using (var destination = new MemoryStream())
            {
                destination.WriteByte(17);
                Assert.Throws<HttpRequestException>(() =>
                    manager.DownloadBusinessSummary(7, 0, 1, AssessmentReportFormat.Pdf, destination));
                Assert.That(destination.ToArray(), Is.EqualTo(new byte[] { 17 }));
                Assert.That(destination.CanWrite, Is.True);
            }
            Assert.That(handler.Calls, Is.EqualTo(1));
            Assert.That(source.CanRead, Is.False);
        }

        [Test]
        public void RequiresWritableDestinationBeforeSending()
        {
            using (var manager = new AssessmentAnalysisManager("synthetic-key"))
            using (var readOnly = new MemoryStream(new byte[0], writable: false))
            {
                Assert.Throws<ArgumentNullException>(() =>
                    manager.DownloadBusinessSummary(7, 0, 1, AssessmentReportFormat.Csv, null));
                Assert.Throws<ArgumentException>(() =>
                    manager.DownloadBusinessSummary(7, 0, 1, AssessmentReportFormat.Csv, readOnly));
            }
            Assert.That(handler.Calls, Is.Zero);
        }

        [Test]
        public void RejectsUndefinedFormatBeforeSending()
        {
            using (var manager = new AssessmentAnalysisManager("synthetic-key"))
            using (var destination = new MemoryStream())
            {
                Assert.Throws<ArgumentOutOfRangeException>(() =>
                    manager.DownloadBusinessSummary(7, 0, 1, (AssessmentReportFormat)123, destination));
            }
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task CallerOrConfiguredTimeoutCanCancelBodyCopy(bool callerCancels)
        {
            var source = new PendingCopyStream();
            handler.ResponseContent = new StreamingOnlyContent(source);
            var previousTimeout = Route4MeConfig.HttpTimeout;
            try
            {
                Route4MeConfig.HttpTimeout = callerCancels ? Timeout.InfiniteTimeSpan : TimeSpan.FromSeconds(1);
                using (var manager = new AssessmentAnalysisManager("synthetic-key"))
                using (var destination = new MemoryStream())
                using (var caller = new CancellationTokenSource())
                {
                    var transfer = manager.DownloadBusinessSummaryAsync(7, 0, 1, AssessmentReportFormat.Xls, destination, caller.Token);
                    await source.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
                    if (callerCancels)
                        caller.Cancel();

                    Assert.CatchAsync<OperationCanceledException>(async () => await transfer.WaitAsync(TimeSpan.FromSeconds(10)));
                    Assert.That(destination.CanWrite, Is.True);
                    Assert.That(source.CanRead, Is.False);
                }
            }
            finally
            {
                Route4MeConfig.HttpTimeout = previousTimeout;
            }
        }

        [Test]
        public void FailedDestinationWriteDisposesResponseAndLeavesDestinationOpen()
        {
            var content = new StreamingOnlyContent(new MemoryStream(new byte[] { 42 }));
            handler.ResponseContent = content;
            using (var manager = new AssessmentAnalysisManager("synthetic-key"))
            using (var fixedCapacity = new MemoryStream(new byte[0], writable: true))
            {
                Assert.Throws<NotSupportedException>(() =>
                    manager.DownloadBusinessSummary(7, 0, 1, AssessmentReportFormat.Xls, fixedCapacity));
                Assert.That(fixedCapacity.CanWrite, Is.True);
                Assert.That(content.Disposed, Is.True);
            }
        }

        private sealed class StreamingOnlyContent : HttpContent
        {
            private readonly Stream source;
            public bool Disposed { get; private set; }

            public StreamingOnlyContent(Stream source)
            {
                this.source = source;
            }

            protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult(source);

            protected override Task SerializeToStreamAsync(Stream stream, TransportContext context)
                => throw new InvalidOperationException("The download must read the body as a stream without prebuffering it.");

            protected override bool TryComputeLength(out long length)
            {
                length = 0;
                return false;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    source.Dispose();
                Disposed = true;
                base.Dispose(disposing);
            }
        }

        private sealed class PendingCopyStream : MemoryStream
        {
            public TaskCompletionSource<bool> Started { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
            {
                Started.TrySetResult(true);
                return Task.Delay(Timeout.Infinite, cancellationToken);
            }
        }
    }
}
