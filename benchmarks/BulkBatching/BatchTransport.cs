using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using Route4MeSDK;

using Route4MeSDKLibrary;

namespace Route4Me.BulkBatchingBenchmarks
{
    public enum ResponsePattern { Accepted, Mixed, Rejected, FalseBody, TransportFailure }

    internal sealed class BatchOperation : IDisposable
    {
        internal long[] Input { get; }
        internal int ChunkSize { get; }
        internal ResponsePattern Pattern { get; }
        internal bool VerifyWire { get; }
        internal ConcurrentQueue<long[]> Requests { get; } = new ConcurrentQueue<long[]>();
        internal ConcurrentQueue<OwnedResponse> Responses { get; } = new ConcurrentQueue<OwnedResponse>();
        internal Func<Task> BeforeResponse { get; set; }
        private int _requestCount;
        internal int RequestCount => _requestCount;

        internal BatchOperation(long[] input, int chunkSize, ResponsePattern pattern, bool verifyWire)
        {
            Input = input;
            ChunkSize = chunkSize;
            Pattern = pattern;
            VerifyWire = verifyWire;
        }

        internal bool Accepts(long[] ids) => Pattern != ResponsePattern.Rejected && Pattern != ResponsePattern.TransportFailure &&
            (Pattern != ResponsePattern.Mixed || ids.Sum(id => id % 7) % 3 != 0);

        internal int ExpectedTotal => BatchInputs.ArrayCopies(Input, ChunkSize).Where(Accepts).Sum(chunk => chunk.Length);

        internal void Record(long[] ids)
        {
            Interlocked.Increment(ref _requestCount);
            if (VerifyWire) Requests.Enqueue(ids);
        }

        internal void Verify(int total, string error)
        {
            BatchInputs.Require(error == "", "The bulk out-error contract changed.");
            BatchInputs.Require(total == ExpectedTotal, "Per-operation reported total changed.");
            var chunks = BatchInputs.ArrayCopies(Input, ChunkSize);
            BatchInputs.VerifyChunks(Input, ChunkSize, chunks);
            BatchInputs.Require(RequestCount == chunks.Length, "Request count changed.");
            var expected = chunks.Select(Key).OrderBy(key => key, StringComparer.Ordinal);
            var actual = Requests.Select(Key).OrderBy(key => key, StringComparer.Ordinal);
            BatchInputs.Require(actual.SequenceEqual(expected), "Request chunk membership, within-chunk order or duplicate multiplicity changed.");
        }

        private static string Key(long[] ids) => string.Join(",", ids.Select(id => id.ToString(CultureInfo.InvariantCulture)));

        public void Dispose()
        {
            while (Responses.TryDequeue(out var response))
                if (!response.WasDisposed) response.Dispose();
        }
    }

    internal sealed class OwnedResponse : HttpResponseMessage
    {
        internal bool WasDisposed { get; private set; }
        internal OwnedResponse(HttpStatusCode status) : base(status) { }
        protected override void Dispose(bool disposing)
        {
            if (disposing) WasDisposed = true;
            base.Dispose(disposing);
        }
    }

    internal sealed class BatchTransport : IDisposable
    {
        private const string Origin = "https://wh.route4me.com";
        private readonly Func<HttpMessageHandler> _savedFactory;
        private readonly int _savedRetries;
        private readonly IDictionary _cache;
        private readonly object _cacheLock;
        private readonly object _savedClient;
        private readonly ConcurrentDictionary<long, BatchOperation> _operations = new ConcurrentDictionary<long, BatchOperation>();
        private readonly ConcurrentQueue<string> _unexpected = new ConcurrentQueue<string>();

        internal BatchTransport()
        {
            _savedFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _savedRetries = Route4MeConfig.RetryCount;
            Route4MeConfig.RetryCount = 0;
            var type = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)type.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = type.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            lock (_cacheLock)
            {
                _savedClient = _cache[Origin];
                _cache.Remove(Origin);
            }
            Route4MeConfig.HttpMessageHandlerFactory = () => new Handler(this);
        }

        internal void Register(long domain, BatchOperation operation)
        {
            BatchInputs.Require(_operations.TryAdd(domain, operation), "Operation domain is already active.");
        }

        internal void Unregister(long domain)
        {
            _operations.TryRemove(domain, out _);
        }

        internal void VerifyNoUnexpectedRequests() => BatchInputs.Require(_unexpected.IsEmpty,
            "Unexpected request in the in-memory batching workload: " + string.Join(", ", _unexpected));

        private async Task<HttpResponseMessage> Send(HttpRequestMessage request)
        {
            if (request.Method != HttpMethod.Delete || request.RequestUri.GetLeftPart(UriPartial.Path) != R4MEInfrastructureSettingsV5.ContactsDeleteMultiple ||
                (request.RequestUri.Query != "" && request.RequestUri.Query != "?") || request.Content == null)
            {
                _unexpected.Enqueue("method/path/query/content");
                throw new InvalidOperationException("Unexpected batch request.");
            }
            var body = JObject.Parse(await request.Content.ReadAsStringAsync().ConfigureAwait(false));
            var ids = body["address_ids"]?.ToObject<long[]>();
            if (ids == null || ids.Length == 0 || !_operations.TryGetValue(ids[0] / BatchInputs.DomainWidth, out var operation))
            {
                _unexpected.Enqueue("IDs/operation");
                throw new InvalidOperationException("Unexpected batch IDs.");
            }
            if (operation.VerifyWire && (body.Properties().Count() != 1 || ids.Any(id => id / BatchInputs.DomainWidth != ids[0] / BatchInputs.DomainWidth)))
            {
                _unexpected.Enqueue("body/domain");
                throw new InvalidOperationException("Unexpected batch body.");
            }
            operation.Record(ids);
            if (operation.BeforeResponse != null) await operation.BeforeResponse().ConfigureAwait(false);
            if (operation.Pattern == ResponsePattern.TransportFailure) throw new HttpRequestException("Synthetic batch transport failure.");
            var accepted = operation.Accepts(ids);
            var bodyStatus = accepted && operation.Pattern != ResponsePattern.FalseBody;
            var response = new OwnedResponse(accepted ? HttpStatusCode.OK : HttpStatusCode.BadRequest)
            {
                RequestMessage = request,
                Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(bodyStatus ? "{\"status\":true}" : "{\"status\":false}")))
            };
            operation.Responses.Enqueue(response);
            return response;
        }

        public void Dispose()
        {
            try
            {
                lock (_cacheLock)
                {
                    var client = _cache[Origin];
                    _cache.Remove(Origin);
                    if (_savedClient != null) _cache[Origin] = _savedClient;
                    if (client != null) ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
                }
            }
            finally
            {
                Route4MeConfig.HttpMessageHandlerFactory = _savedFactory;
                Route4MeConfig.RetryCount = _savedRetries;
            }
        }

        private sealed class Handler : HttpMessageHandler
        {
            private readonly BatchTransport _transport;
            internal Handler(BatchTransport transport) { _transport = transport; }
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => _transport.Send(request);
        }
    }
}
