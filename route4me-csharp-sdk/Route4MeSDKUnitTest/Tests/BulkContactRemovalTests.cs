using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK.FastProcessing;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class BulkContactRemovalTests
    {
        private readonly RecordingHandler _handler = new RecordingHandler();
        private Func<HttpMessageHandler> _previousFactory;

        [OneTimeSetUp]
        public void InstallInMemoryTransport()
        {
            if (Environment.GetEnvironmentVariable("R4M_OFFLINE_BULK_REMOVAL") != "1")
                Assert.Ignore("Run in the isolated bulk-contact test process.");

            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
        }

        [OneTimeTearDown]
        public void RestoreTransport()
        {
            if (Environment.GetEnvironmentVariable("R4M_OFFLINE_BULK_REMOVAL") == "1")
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
        }

        [SetUp]
        public void ClearRecordedRequests()
        {
            _handler.Requests.Clear();
            _handler.StatusFor = ids => HttpStatusCode.OK;
        }

        [Test]
        public void RepeatedAndEmptyCallsOnlySendTheCurrentContacts()
        {
            var remover = new FastBulkRemoveContacts("offline") { RemoveContactsChunkSize = 2 };
            Assert.That(remover.RemoveAddressBookContacts(new long[] { 1, 2, 3 }, out var error), Is.EqualTo(3));
            Assert.That(error, Is.Empty);
            Assert.That(remover.RemoveAddressBookContacts(Array.Empty<long>(), out _), Is.Zero);
            Assert.That(remover.TotalRemovedContacts, Is.Zero);
            Assert.That(remover.RemoveAddressBookContacts(new long[] { 4, 5 }, out _), Is.EqualTo(2));
            Assert.That(remover.TotalRemovedContacts, Is.EqualTo(2));
            Assert.That(_handler.Requests.Select(ids => string.Join(",", ids)),
                Is.EquivalentTo(new[] { "1,2", "3", "4,5" }));
        }

        [Test]
        public void SeparateInstancesNeverReplayAnotherInstancesIds()
        {
            var first = new FastBulkRemoveContacts("offline");
            var second = new FastBulkRemoveContacts("offline");
            Assert.That(first.RemoveAddressBookContacts(new long[] { 7 }, out _), Is.EqualTo(1));
            Assert.That(second.RemoveAddressBookContacts(new long[] { 8, 9 }, out _), Is.EqualTo(2));
            Assert.That(first.TotalRemovedContacts, Is.EqualTo(1));
            Assert.That(_handler.Requests.SelectMany(ids => ids), Is.EquivalentTo(new long[] { 7, 8, 9 }));
        }

        [Test]
        public void OnlySuccessfulChunksContributeToTheTotal()
        {
            var remover = new FastBulkRemoveContacts("offline") { RemoveContactsChunkSize = 1 };
            var input = Enumerable.Range(1, 257).Select(i => (long)i).ToArray();
            _handler.StatusFor = ids => ids[0] % 5 == 0 ? HttpStatusCode.BadRequest : HttpStatusCode.OK;
            var removed = remover.RemoveAddressBookContacts(input, out var error);
            Assert.That(error, Is.Empty);
            Assert.That(removed, Is.EqualTo(input.Count(id => id % 5 != 0)));
            Assert.That(remover.TotalRemovedContacts, Is.EqualTo(removed));
            Assert.That(_handler.Requests.SelectMany(ids => ids), Is.EquivalentTo(input));
        }

        [Test]
        public async Task OverlappingCallsKeepTheirOwnTotals()
        {
            var remover = new FastBulkRemoveContacts("offline");
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            _handler.StatusFor = ids =>
            {
                if (ids[0] == 41)
                {
                    entered.Set();
                    if (!release.Wait(TimeSpan.FromSeconds(20))) throw new TimeoutException();
                }
                return HttpStatusCode.OK;
            };

            var first = Task.Factory.StartNew(() => remover.RemoveAddressBookContacts(new long[] { 41 }, out _),
                CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            try
            {
                Assert.That(entered.Wait(TimeSpan.FromSeconds(15)), Is.True);
                Assert.That(remover.RemoveAddressBookContacts(new long[] { 42, 43 }, out _), Is.EqualTo(2));
            }
            finally
            {
                release.Set();
                await first.WaitAsync(TimeSpan.FromSeconds(15));
            }

            Assert.That(await first, Is.EqualTo(1));
            Assert.That(remover.TotalRemovedContacts, Is.EqualTo(2));
            Assert.That(_handler.Requests.SelectMany(ids => ids), Is.EquivalentTo(new long[] { 41, 42, 43 }));
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            internal ConcurrentQueue<long[]> Requests { get; } = new ConcurrentQueue<long[]>();
            internal Func<long[], HttpStatusCode> StatusFor { get; set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                if (request.Method != HttpMethod.Delete || !request.RequestUri.AbsolutePath.EndsWith("/address-book/addresses/delete", StringComparison.Ordinal))
                    throw new InvalidOperationException("Unexpected bulk contact request");

                var body = JObject.Parse(await request.Content.ReadAsStringAsync());
                var ids = body["address_ids"].ToObject<long[]>();
                Requests.Enqueue(ids);
                var status = StatusFor(ids);
                var json = status == HttpStatusCode.OK ? "{\"status\":true}" : "{\"status\":false}";
                return new HttpResponseMessage(status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(json)))
                };
            }
        }
    }
}