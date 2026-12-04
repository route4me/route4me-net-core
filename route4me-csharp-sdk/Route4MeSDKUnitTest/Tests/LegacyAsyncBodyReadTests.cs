using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using Newtonsoft.Json;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes;
using Route4MeSDKLibrary.DataTypes.V5.Orders;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class LegacyAsyncBodyReadTests
    {
        private const string Payload = "{\"route_id\":\"fixture-route\",\"optimization_problem_id\":\"fixture-optimization\",\"parameters\":{\"route_name\":\"Montréal 東京\"}}";
        private static readonly string[] Bodies = { Payload, "null", "", "{", "true", "false", "{} {}" };
        private readonly string _origin = new Uri(R4MEInfrastructureSettings.ApiHost).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private BodyHandler _handler;

        public static IEnumerable<TestCaseData> AsyncOnlyCases()
        {
            for (int endpoint = 0; endpoint < 2; endpoint++)
                for (int encoding = 0; encoding < 4; encoding++)
                    yield return new TestCaseData(endpoint, encoding).SetName($"AsyncOnly_{endpoint}_{encoding}");
        }

        public static IEnumerable<TestCaseData> ParserCases()
        {
            for (int endpoint = 0; endpoint < 2; endpoint++)
                for (int scenario = 0; scenario < Bodies.Length; scenario++)
                    yield return new TestCaseData(endpoint, scenario).SetName($"ParserParity_{endpoint}_{scenario}");
        }

        public static IEnumerable<TestCaseData> FailureCases()
        {
            for (int endpoint = 0; endpoint < 2; endpoint++)
                for (int failure = 1; failure <= 2; failure++)
                    yield return new TestCaseData(endpoint, failure).SetName($"ReadFailure_{endpoint}_{failure}");
        }

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new BodyHandler();
            lock (_cacheLock)
            {
                _previousClient = _cache[_origin];
                _cache.Remove(_origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            _handler.Body?.Release();
            lock (_cacheLock)
            {
                var testClient = _cache[_origin];
                _cache.Remove(_origin);
                if (_previousClient != null) _cache.Add(_origin, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
            }
            _handler.Dispose();
        }

        [TestCaseSource(nameof(AsyncOnlyCases))]
        public async Task PublicAsyncMethodsReadAsyncOnlyBodies(int endpoint, int encoding)
        {
            var stream = new ObservedStream(Encode(Payload, encoding), true, true);
            _handler.Body = stream;
            var pending = Invoke(endpoint);
            try
            {
                await stream.FirstAsyncRead.Task.WaitAsync(TimeSpan.FromSeconds(10));
                Assert.That(pending.IsCompleted, Is.False, "The public call must return before the gated body is available.");
            }
            finally
            {
                stream.Release();
                await pending.WaitAsync(TimeSpan.FromSeconds(10));
            }
            var result = await pending;
            TestContext.WriteLine($"Body reads: sync={stream.SyncReads}, async={stream.AsyncReads}.");
            Assert.That(result.Item2, Is.Empty);
            AssertPayload(result.Item1, endpoint);
            Assert.That(stream.SyncReads, Is.Zero);
            Assert.That(stream.AsyncReads, Is.GreaterThan(0));
            Assert.That(stream.IsDisposed, Is.True);
            AssertRequest(endpoint);
        }

        [TestCaseSource(nameof(ParserCases))]
        public async Task PublicAsyncMethodsPreserveSynchronousDecoderResults(int endpoint, int scenario)
        {
            var bytes = Encode(Bodies[scenario], 0);
            object expected = null;
            string expectedError = string.Empty;
            using (var control = new MemoryStream(bytes))
            {
                try
                {
                    expected = endpoint == 0 ? (object)control.ReadObjectNew<DataObject>() : control.ReadObjectNew<DataObjectRoute>();
                }
                catch (Exception error)
                {
                    expectedError = error.Message;
                }
            }
            var stream = new ObservedStream(bytes, false, false);
            _handler.Body = stream;
            var result = await Invoke(endpoint);
            Assert.That(result.Item2, Is.EqualTo(expectedError));
            Assert.That(JsonConvert.SerializeObject(result.Item1), Is.EqualTo(JsonConvert.SerializeObject(expected)));
            if (scenario == 0) AssertPayload(result.Item1, endpoint);
            Assert.That(stream.IsDisposed, Is.True);
            AssertRequest(endpoint);
        }

        [TestCaseSource(nameof(FailureCases))]
        public async Task PublicAsyncMethodsPreserveBodyReadErrors(int endpoint, int failure)
        {
            var stream = new ObservedStream(Encode(Payload, 0), false, false) { Failure = failure };
            _handler.Body = stream;
            var result = await Invoke(endpoint);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.EqualTo(failure == 1 ? "Synthetic body failure." : "Synthetic body cancellation."));
            Assert.That(stream.IsDisposed, Is.True);
            AssertRequest(endpoint);
        }

        [TestCase(0, TestName = "HttpFailure_0")]
        [TestCase(1, TestName = "HttpFailure_1")]
        public async Task HttpFailuresKeepTheExistingErrorResult(int endpoint)
        {
            _handler.Body = new ObservedStream(Encode(Payload, 0), true, false);
            _handler.Status = HttpStatusCode.BadRequest;
            var result = await Invoke(endpoint);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Does.Contain("400"));
            Assert.That(_handler.Body.SyncReads, Is.Zero);
            Assert.That(_handler.Body.AsyncReads, Is.Zero);
            AssertRequest(endpoint);
        }

        [TestCase(0, TestName = "SyncControl_0")]
        [TestCase(1, TestName = "SyncControl_1")]
        [TestCase(2, TestName = "SyncControl_2")]
        [TestCase(3, TestName = "SyncControl_3")]
        public void PublicSynchronousStreamDecoderKeepsItsBehavior(int encoding)
        {
            using (var stream = new ObservedStream(Encode(Payload, encoding), false, false))
            {
                var result = stream.ReadObjectNew<DataObjectRoute>();
                AssertPayload(result, 1);
                Assert.That(stream.SyncReads, Is.GreaterThan(0));
                Assert.That(stream.AsyncReads, Is.Zero);
                Assert.That(stream.IsDisposed, Is.False, "The public decoder does not own its input stream.");
            }
        }

        [TestCase(0, TestName = "Normalizer_0")]
        [TestCase(1, TestName = "Normalizer_1")]
        [TestCase(2, TestName = "Normalizer_2")]
        [TestCase(3, TestName = "Normalizer_3")]
        [TestCase(4, TestName = "Normalizer_4")]
        [TestCase(5, TestName = "Normalizer_5")]
        [TestCase(6, TestName = "Normalizer_6")]
        [TestCase(7, TestName = "Normalizer_7")]
        public async Task AsyncDecoderRetainsEachExistingStreamNormalization(int scenario)
        {
            Type[] types =
            {
                typeof(GetAddressBookContactsResponse), typeof(Route4MeSDK.DataTypes.V5.AddressBookContact),
                typeof(Route4MeSDK.DataTypes.V5.AddressBookContact[]), typeof(OrderHistoryResponse),
                typeof(DataObjectRoute[]), typeof(Route4MeSDK.DataTypes.V5.DataObjectRoute[]),
                typeof(Route4MeSDK.DataTypes.V5.StatusResponse), typeof(Route4MeSDK.DataTypes.V5.StatusResponse)
            };
            const string blacklist = "{\"schedule_blacklist\":[[\"2030-01-01\"]],\"address_id\":17}";
            string[] bodies =
            {
                "{\"results\":[{\"schedule\":{\"enabled\":true,\"mode\":\"daily\"},\"address_id\":17}],\"total\":1}",
                blacklist, "[" + blacklist + "]",
                "{\"next_page_cursor\":\"fixture-cursor\",\"results\":[{\"member_id\":4102444800,\"root_member_id\":4102444801,\"order_diffs\":\"[]\",\"order_model\":\"{}\"}]}",
                Payload, Payload, "true", "false"
            };
            var syncReader = typeof(R4MeUtils).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(method => method.Name == "ReadObjectNew" && method.GetParameters()[0].ParameterType == typeof(Stream))
                .MakeGenericMethod(types[scenario]);
            var asyncReader = typeof(R4MeUtils).GetMethod("ReadObjectNewAsync", BindingFlags.NonPublic | BindingFlags.Static)
                .MakeGenericMethod(types[scenario]);
            using (var control = new MemoryStream(Encode(bodies[scenario], 0)))
            using (var stream = new ObservedStream(Encode(bodies[scenario], 0), true, false))
            {
                var expected = syncReader.Invoke(null, new object[] { control });
                AssertNormalization(expected, scenario);
                var pending = (Task)asyncReader.Invoke(null, new object[] { stream });
                await pending.WaitAsync(TimeSpan.FromSeconds(10));
                var result = pending.GetType().GetProperty("Result").GetValue(pending);
                Assert.That(JsonConvert.SerializeObject(result), Is.EqualTo(JsonConvert.SerializeObject(expected)));
                AssertNormalization(result, scenario);
                Assert.That(stream.SyncReads, Is.Zero);
                Assert.That(stream.AsyncReads, Is.GreaterThan(0));
                Assert.That(stream.IsDisposed, Is.False);
            }
        }

        [Test(TestName = "StringOverloadControl")]
        public void PublicStringOverloadStillDoesNotNormalizeBareBooleans()
        {
            Assert.Throws<JsonSerializationException>(() => R4MeUtils.ReadObjectNew<Route4MeSDK.DataTypes.V5.StatusResponse>("true"));
        }

        private static void AssertNormalization(object result, int scenario)
        {
            Assert.That(result, Is.Not.Null);
            switch (scenario)
            {
                case 0:
                    var contacts = (GetAddressBookContactsResponse)result;
                    Assert.That(contacts.Total, Is.EqualTo(1));
                    Assert.That(contacts.Results.Single().Schedule.Single().Enabled, Is.True);
                    Assert.That(contacts.Results.Single().Schedule.Single().Mode, Is.EqualTo("daily"));
                    break;
                case 1:
                    Assert.That(((Route4MeSDK.DataTypes.V5.AddressBookContact)result).ScheduleBlacklist, Is.Null);
                    break;
                case 2:
                    Assert.That(((Route4MeSDK.DataTypes.V5.AddressBookContact[])result).Single().ScheduleBlacklist, Is.Null);
                    break;
                case 3:
                    var history = (OrderHistoryResponse)result;
                    Assert.That(history.NextPageCursor, Is.EqualTo("fixture-cursor"));
                    Assert.That(history.Results.Single().MemberId, Is.EqualTo(4102444800L));
                    Assert.That(history.Results.Single().RootMemberId, Is.EqualTo(4102444801L));
                    Assert.That(history.Results.Single().Diffs, Is.Empty);
                    Assert.That(history.Results.Single().OrderModel, Is.Not.Null);
                    break;
                case 4:
                    Assert.That(((DataObjectRoute[])result).Single().RouteId, Is.EqualTo("fixture-route"));
                    break;
                case 5:
                    Assert.That(((Route4MeSDK.DataTypes.V5.DataObjectRoute[])result).Single().RouteId, Is.EqualTo("fixture-route"));
                    break;
                default:
                    Assert.That(((Route4MeSDK.DataTypes.V5.StatusResponse)result).Status, Is.EqualTo(scenario == 6));
                    break;
            }
        }

        private static void AssertPayload(object value, int endpoint)
        {
            Assert.That(value, Is.Not.Null);
            var result = (DataObjectBase)value;
            Assert.That(result.OptimizationProblemId, Is.EqualTo("fixture-optimization"));
            Assert.That(result.Parameters.RouteName, Is.EqualTo("Montréal 東京"));
            if (endpoint == 1) Assert.That(((DataObjectRoute)value).RouteId, Is.EqualTo("fixture-route"));
        }

        private static async Task<Tuple<object, string>> Invoke(int endpoint)
        {
            // The in-memory handler receives an empty key; no credentials enter request URLs.
            var manager = new Route4MeManager(string.Empty);
            if (endpoint == 0)
            {
                var result = await manager.GetOptimizationAsync(new OptimizationParameters { OptimizationProblemID = "fixture-optimization" });
                return Tuple.Create((object)result.Item1, result.Item2);
            }
            else
            {
                var result = await manager.GetRouteAsync(new RouteParametersQuery { RouteId = "fixture-route", ShiftByTimeZone = false });
                return Tuple.Create((object)result.Item1, result.Item2);
            }
        }

        private void AssertRequest(int endpoint)
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo(endpoint == 0 ? "/api.v4/optimization_problem.php" : "/api.v4/route.php"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["api_key"], Is.Null);
            Assert.That(_handler.HasAuthorization, Is.False);
            Assert.That(_handler.HasRequestContent, Is.False);
        }

        private static byte[] Encode(string value, int encoding)
        {
            Encoding selected = encoding == 0 ? new UTF8Encoding(false) : encoding == 1 ? new UTF8Encoding(true) : encoding == 2 ? Encoding.Unicode : Encoding.BigEndianUnicode;
            return selected.GetPreamble().Concat(selected.GetBytes(value)).ToArray();
        }

        private sealed class BodyHandler : HttpMessageHandler
        {
            public ObservedStream Body { get; set; }
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Count { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public bool HasAuthorization { get; private set; }
            public bool HasRequestContent { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Method = request.Method;
                Uri = request.RequestUri;
                HasAuthorization = request.Headers.Authorization != null;
                HasRequestContent = request.Content != null;
                return Task.FromResult(new HttpResponseMessage(Status) { Content = new StreamContent(Body), RequestMessage = request });
            }
        }

        private sealed class ObservedStream : Stream
        {
            private readonly MemoryStream _data;
            private readonly bool _asyncOnly;
            private readonly TaskCompletionSource<bool> _gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public ObservedStream(byte[] data, bool asyncOnly, bool gated)
            {
                _data = new MemoryStream(data);
                _asyncOnly = asyncOnly;
                if (!gated) Release();
            }

            public int SyncReads { get; private set; }
            public int AsyncReads { get; private set; }
            public TaskCompletionSource<bool> FirstAsyncRead { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public int Failure { get; set; }
            public bool IsDisposed { get; private set; }
            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public void Release() => _gate.TrySetResult(true);
            public override void Flush() => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            public override int Read(byte[] buffer, int offset, int count)
            {
                SyncReads++;
                if (_asyncOnly) throw new NotSupportedException("Synchronous body read is not supported.");
                ThrowIfFaulted();
                return _data.Read(buffer, offset, Math.Min(count, 7));
            }

            public override int Read(Span<byte> buffer)
            {
                SyncReads++;
                if (_asyncOnly) throw new NotSupportedException("Synchronous body read is not supported.");
                ThrowIfFaulted();
                return _data.Read(buffer.Slice(0, Math.Min(buffer.Length, 7)));
            }

            public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                AsyncReads++;
                FirstAsyncRead.TrySetResult(true);
                await _gate.Task.ConfigureAwait(false);
                await Task.Yield();
                cancellationToken.ThrowIfCancellationRequested();
                ThrowIfFaulted();
                return _data.Read(buffer, offset, Math.Min(count, 7));
            }

            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                AsyncReads++;
                FirstAsyncRead.TrySetResult(true);
                await _gate.Task.ConfigureAwait(false);
                await Task.Yield();
                cancellationToken.ThrowIfCancellationRequested();
                ThrowIfFaulted();
                return _data.Read(buffer.Span.Slice(0, Math.Min(buffer.Length, 7)));
            }

            private void ThrowIfFaulted()
            {
                if (Failure == 1) throw new IOException("Synthetic body failure.");
                if (Failure == 2) throw new OperationCanceledException("Synthetic body cancellation.");
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    IsDisposed = true;
                    Release();
                    _data.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}