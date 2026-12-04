using System;
using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.TrackingHistory;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class TrackingHistoryExportTests
    {
        private static readonly string Origin = new Uri(R4MEInfrastructureSettingsV5.TrackingHistoryExport).GetLeftPart(UriPartial.Authority);
        private string _previousKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;
        private string _file;
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            _previousKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "unused");
            _previousOutput = Console.Out;
            _previousError = Console.Error;
            _output = new StringWriter();
            Console.SetOut(_output);
            Console.SetError(_output);
            _file = Path.Combine(Path.GetTempPath(), "tracking-history-fixture-" + Guid.NewGuid().ToString("N"));
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClient = _cache[Origin];
                _cache.Remove(Origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var client = _cache[Origin];
                _cache.Remove(Origin);
                if (_previousClient != null) _cache.Add(Origin, _previousClient);
                if (client != null) ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
            if (File.Exists(_file)) File.Delete(_file);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        [TestCase(11)]
        public async Task FileBytesAreReturnedWithoutDecoding(int scenario)
        {
            var files = new[]
            {
                Encoding.UTF8.GetBytes("lat,lng\r\n1.25,2.5\r\n"),
                new byte[] { 0xef, 0xbb, 0xbf, 0x7b, 0x7d },
                new byte[] { 0xff, 0xfe, 0x3c, 0, 0x2f, 0, 0x3e, 0 },
                new byte[] { 0, 0x80, 0xff, 0xe9 },
                Array.Empty<byte>(),
                Encoding.UTF8.GetBytes("{invalid-json, 東京\r\n")
            };
            _handler.Body = files[scenario / 2];
            _handler.MediaType = new[] { "text/csv", "application/json", "text/xml", "text/html", "text/csv", "application/json" }[scenario / 2];
            var response = await Read(scenario % 2 != 0, null);
            Assert.That(response.Item2, Is.Null);
            Assert.That(response.Item1, Is.Not.Null);
            Assert.That(response.Item1, Is.EqualTo(_handler.Body));
            AssertRequest();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task AllFiltersRetainValuesAcrossCultures(int scenario)
        {
            var previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(scenario < 2 ? "en-US" : "ar-SA");
                var request = new TrackingHistoryExportQuery
                {
                    DeviceId = "device +&東京",
                    MemberId = 9007199254740993L,
                    Format = "xml",
                    TimePeriod = "custom",
                    LastPosition = false,
                    StartDate = 0,
                    EndDate = 4102444800L,
                    ShowCd = true,
                    ShowMmd = false,
                    RouteId = "route /?&=",
                    Download = true,
                    TimeZone = "Etc/GMT+1"
                };
                var response = await Read(scenario % 2 != 0, request);
                Assert.That(response.Item2, Is.Null);
                var query = ReadNamedQuery();
                Assert.That(query.Count, Is.EqualTo(12));
                Assert.That(query["device_id"], Is.EqualTo(request.DeviceId));
                Assert.That(query["member_id"], Is.EqualTo("9007199254740993"));
                Assert.That(query["format"], Is.EqualTo("xml"));
                Assert.That(query["time_period"], Is.EqualTo("custom"));
                Assert.That(query["last_position"], Is.EqualTo("false"));
                Assert.That(query["start_date"], Is.EqualTo("0"));
                Assert.That(query["end_date"], Is.EqualTo("4102444800"));
                Assert.That(query["show_cd"], Is.EqualTo("true"));
                Assert.That(query["show_mmd"], Is.EqualTo("false"));
                Assert.That(query["route_id"], Is.EqualTo(request.RouteId));
                Assert.That(query["download"], Is.EqualTo("true"));
                Assert.That(query["tz"], Is.EqualTo(request.TimeZone));
                Assert.That(request.MemberId, Is.EqualTo(9007199254740993L));
                Assert.That(request.LastPosition, Is.False);
                AssertRequest();
            }
            finally { CultureInfo.CurrentCulture = previousCulture; }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        [TestCase(11)]
        [TestCase(12)]
        [TestCase(13)]
        [TestCase(14)]
        [TestCase(15)]
        [TestCase(16)]
        [TestCase(17)]
        [TestCase(18)]
        [TestCase(19)]
        [TestCase(20)]
        [TestCase(21)]
        [TestCase(22)]
        [TestCase(23)]
        public async Task EachOptionalFilterIsIndependent(int scenario)
        {
            var requests = new[]
            {
                new TrackingHistoryExportQuery { DeviceId = "device" },
                new TrackingHistoryExportQuery { MemberId = 0 },
                new TrackingHistoryExportQuery { Format = "csv" },
                new TrackingHistoryExportQuery { TimePeriod = "custom" },
                new TrackingHistoryExportQuery { LastPosition = false },
                new TrackingHistoryExportQuery { StartDate = 0 },
                new TrackingHistoryExportQuery { EndDate = 0 },
                new TrackingHistoryExportQuery { ShowCd = false },
                new TrackingHistoryExportQuery { ShowMmd = false },
                new TrackingHistoryExportQuery { RouteId = "route" },
                new TrackingHistoryExportQuery { Download = false },
                new TrackingHistoryExportQuery { TimeZone = "UTC" }
            };
            var names = new[] { "device_id", "member_id", "format", "time_period", "last_position", "start_date", "end_date", "show_cd", "show_mmd", "route_id", "download", "tz" };
            var values = new[] { "device", "0", "csv", "custom", "false", "0", "0", "false", "false", "route", "false", "UTC" };
            var response = await Read(scenario % 2 != 0, requests[scenario / 2]);
            Assert.That(response.Item2, Is.Null);
            var query = ReadNamedQuery();
            Assert.That(query.Count, Is.EqualTo(1));
            Assert.That(query[names[scenario / 2]], Is.EqualTo(values[scenario / 2]));
            AssertRequest();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task EmptyQueriesOmitAllFilters(int scenario)
        {
            var response = await Read(scenario % 2 != 0, scenario < 2 ? null : new TrackingHistoryExportQuery());
            Assert.That(response.Item2, Is.Null);
            Assert.That(ReadNamedQuery().Count, Is.Zero);
            AssertRequest();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task HttpErrorsNeverReturnFileBytes(int scenario)
        {
            _handler.Status = scenario < 2 ? HttpStatusCode.BadRequest : HttpStatusCode.NotAcceptable;
            _handler.Body = Encoding.UTF8.GetBytes("{\"status\":false,\"code\":406,\"messages\":{}}");
            var response = await Read(scenario % 2 != 0, null);
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2, Is.Not.Null);
            Assert.That(response.Item2.Status, Is.False);
            AssertRequest();
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task ReadFailuresKeepTheExistingErrorResult(int scenario)
        {
            _handler.FailRead = true;
            var response = await Read(scenario != 0, null);
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2, Is.Not.Null);
            Assert.That(response.Item2.Status, Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void ExistingDataContractReadersRemainUnchanged(int scenario)
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(scenario == 0 ? "{\"type\":\"circle\",\"data\":[\"0,0\",\"1000\"]}" : "{")))
            {
                if (scenario == 0)
                {
                    var result = stream.ReadObject<Territory>();
                    Assert.That(result.Type, Is.EqualTo("circle"));
                    Assert.That(result.Data, Is.EqualTo(new[] { "0,0", "1000" }));
                }
                else Assert.Catch<SerializationException>(() => stream.ReadObject<Territory>());
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public async Task ExampleSavesExactBytesForEachFormat(int scenario)
        {
            _handler.Body = new byte[] { 0xff, 0xfe, 0x7b, 0, 0, 0x80, 0xe9 };
            var format = new[] { "csv", "json", "xml" }[scenario / 2];
            var args = Arguments(scenario % 2 != 0, format);
            Assert.That(await TrackingHistoryExportExample.RunAsync(args), Is.Zero);
            Assert.That(File.ReadAllBytes(_file), Is.EqualTo(_handler.Body));
            Assert.That(_output.ToString(), Is.EqualTo("Saved 7 bytes." + Environment.NewLine));
            var query = ReadNamedQuery();
            Assert.That(query.Count, Is.EqualTo(6));
            Assert.That(query["member_id"], Is.EqualTo("9007199254740993"));
            Assert.That(query["format"], Is.EqualTo(format));
            Assert.That(query["time_period"], Is.EqualTo("custom"));
            Assert.That(query["start_date"], Is.EqualTo("0"));
            Assert.That(query["end_date"], Is.EqualTo("4102444800"));
            Assert.That(query["download"], Is.EqualTo("true"));
            AssertRequest();
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task ExampleCreatesAnEmptyFileForAnEmptyResponse(int scenario)
        {
            _handler.Body = Array.Empty<byte>();
            Assert.That(await TrackingHistoryExportExample.RunAsync(Arguments(scenario != 0)), Is.Zero);
            Assert.That(File.Exists(_file), Is.True);
            Assert.That(File.ReadAllBytes(_file), Is.Empty);
            Assert.That(_output.ToString(), Is.EqualTo("Saved 0 bytes." + Environment.NewLine));
        }

        [Test]
        public async Task ExistingFileIsNeverOverwritten()
        {
            var original = new byte[] { 1, 2, 3 };
            File.WriteAllBytes(_file, original);
            Assert.That(await TrackingHistoryExportExample.RunAsync(Arguments(false)), Is.EqualTo(2));
            Assert.That(File.ReadAllBytes(_file), Is.EqualTo(original));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public async Task MissingKeySendsNoRequestAndCreatesNoFile()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await TrackingHistoryExportExample.RunAsync(Arguments(false)), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(File.Exists(_file), Is.False);
        }

        [Test]
        public async Task HelpSendsNoRequestAndCreatesNoFile()
        {
            Assert.That(await TrackingHistoryExportExample.RunAsync(new[] { "tracking-history-export", "--help" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(File.Exists(_file), Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task FailedExportsCreateNoFileOrPrivateOutput(int scenario)
        {
            if (scenario == 0) _handler.Status = HttpStatusCode.NotAcceptable;
            else _handler.FailRead = true;
            Assert.That(await TrackingHistoryExportExample.RunAsync(Arguments(true)), Is.EqualTo(1));
            Assert.That(File.Exists(_file), Is.False);
            Assert.That(_output.ToString(), Is.EqualTo("The tracking history could not be exported to the new file." + Environment.NewLine));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        public async Task InvalidExampleArgumentsSendNoRequest(int scenario)
        {
            var args = Arguments(false);
            if (scenario == 0) args = Array.Empty<string>();
            if (scenario == 1) args[0] = "unrelated";
            if (scenario == 2) args[1] = "-1";
            if (scenario == 3) args[2] = "unsupported";
            if (scenario == 4) args[3] = "1.5";
            if (scenario == 5) args[4] = "9223372036854775808";
            if (scenario == 6) { args[3] = "2"; args[4] = "1"; }
            if (scenario == 7) args[5] = " ";
            if (scenario == 8) args[5] = "--async";
            if (scenario == 9) { args = Arguments(true); args[6] = "--other"; }
            Assert.That(await TrackingHistoryExportExample.RunAsync(args), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(File.Exists(_file), Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task PublicAsyncExportAcceptsAsyncOnlyResponseStreams(int scenario)
        {
            _handler.Body = scenario == 0 ? new byte[] { 0xff, 0, 0x80, 0xe9, 1 } : Array.Empty<byte>();
            _handler.UseAsyncOnlyStream = true;
            var response = await new TrackingHistoryManagerV5("unused").ExportTrackingHistoryAsync(null);
            Assert.That(response.Item2, Is.Null);
            Assert.That(response.Item1, Is.EqualTo(_handler.Body));
            Assert.That(_handler.AsyncSource.AsyncReads, Is.GreaterThan(0));
            Assert.That(_handler.AsyncSource.SyncReads, Is.Zero);
            AssertRequest();
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task AsyncFileReaderNeverUsesSynchronousReads(int scenario)
        {
            var bytes = scenario == 0 ? new byte[] { 0xff, 0, 0x80, 0xe9, 1 } : Array.Empty<byte>();
            using (var stream = new AsyncOnlyStream(bytes))
            {
                var reader = typeof(TrackingHistoryManagerV5).Assembly.GetType("Route4MeSDKLibrary.Managers.TrackingHistoryFileResponse");
                var operation = (Task)reader.GetMethod("ReadAsync", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { stream });
                await operation;
                var result = operation.GetType().GetProperty("Result").GetValue(operation);
                var content = (byte[])reader.GetProperty("Content", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(result);
                Assert.That(content, Is.EqualTo(bytes));
                Assert.That(stream.AsyncReads, Is.GreaterThan(0));
                Assert.That(stream.SyncReads, Is.Zero);
            }
        }

        private string[] Arguments(bool asynchronous, string format = "csv")
        {
            var args = new[] { "tracking-history-export", "9007199254740993", format, "0", "4102444800", _file };
            if (!asynchronous) return args;
            var expanded = new string[7];
            Array.Copy(args, expanded, args.Length);
            expanded[6] = "--async";
            return expanded;
        }

        private static async Task<Tuple<byte[], ResultResponse>> Read(bool asynchronous, TrackingHistoryExportQuery query)
        {
            var manager = new TrackingHistoryManagerV5("unused");
            if (asynchronous) return await manager.ExportTrackingHistoryAsync(query);
            var result = manager.ExportTrackingHistory(query, out var error);
            return Tuple.Create(result, error);
        }

        private NameValueCollection ReadNamedQuery()
        {
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            if (query.GetValues(null) != null)
            {
                Assert.That(query.GetValues(null), Is.EqualTo(new[] { string.Empty }));
                query.Remove(null);
            }
            return query;
        }

        private void AssertRequest()
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo("https://wh.route4me.com/modules/api/v5.0/tracking-history/export"));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.Uri.Query, Does.Not.Contain("api_key"));
            Assert.That(_handler.Uri.Query, Does.Not.Contain("unused"));
            Assert.That(_handler.HasBody, Is.False);
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public byte[] Body { get; set; } = Encoding.UTF8.GetBytes("dummy,file\r\n");
            public string MediaType { get; set; } = "text/csv";
            public bool FailRead { get; set; }
            public bool UseAsyncOnlyStream { get; set; }
            public AsyncOnlyStream AsyncSource { get; private set; }
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }
            public bool HasBody { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                HasBody = request.Content != null;
                HttpContent content = FailRead ? new FaultingContent() : new ByteArrayContent(Body);
                if (UseAsyncOnlyStream)
                {
                    AsyncSource = new AsyncOnlyStream(Body);
                    content.Dispose();
                    content = new StreamContent(AsyncSource);
                }
                content.Headers.ContentType = new MediaTypeHeaderValue(MediaType);
                return Task.FromResult(new HttpResponseMessage(Status) { Content = content });
            }
        }

        private sealed class AsyncOnlyStream : Stream
        {
            private readonly byte[] _bytes;
            private int _position;

            public AsyncOnlyStream(byte[] bytes) { _bytes = bytes; }
            public int AsyncReads { get; private set; }
            public int SyncReads { get; private set; }
            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { throw new NotSupportedException(); }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
            public override int Read(byte[] buffer, int offset, int count)
            {
                SyncReads++;
                throw new NotSupportedException("Synchronous reads are forbidden.");
            }

            public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                await Task.Yield();
                cancellationToken.ThrowIfCancellationRequested();
                AsyncReads++;
                int read = Math.Min(Math.Min(count, 2), _bytes.Length - _position);
                Array.Copy(_bytes, _position, buffer, offset, read);
                _position += read;
                return read;
            }
        }

        private sealed class FaultingContent : HttpContent
        {
            protected override Task SerializeToStreamAsync(Stream stream, TransportContext context)
            {
                return Task.FromException(new IOException("Synthetic read failure."));
            }

            protected override bool TryComputeLength(out long length)
            {
                length = 0;
                return false;
            }
        }
    }
}