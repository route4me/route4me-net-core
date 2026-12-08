using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKTest.Examples.Telematics;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class TelematicsConnectionListTests
    {
        private const string Endpoint = "https://wh.route4me.com/modules/api/v5.0/telematics/connections";
        private const string Credential = "synthetic-api-key";
        private Func<HttpMessageHandler> previousFactory;
        private RecordingHandler transport;
        private TelematicsConnectionListManagerV5 manager;

        [SetUp]
        public void SetUp()
        {
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            transport = new RecordingHandler();
            Route4MeConfig.HttpMessageHandlerFactory = () => new Wrapper(transport);
            manager = new TelematicsConnectionListManagerV5(Credential);
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            manager.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReadsBareArrayAndPreservesFields(bool useAsync)
        {
            transport.Body = """
                [{"id":9007199254740993,"user_id":3100000000,"root_member_id":3200000000,"name":"alpha",
                  "vendor":"vendor","host":"vendor.invalid","api_key":"synthetic-returned-key","account_id":"001",
                  "username":"test-user","password":"synthetic-password","connection_token":"synthetic-connection-token",
                  "vendor_id":7,"is_enabled":true,"vehicle_position_refresh_rate":8,"max_idle_time":9,
                  "synced_vehicles_count":3,"synced_addresses_count":4,"total_vehicles_count":5,"total_addresses_count":6,
                  "last_vehicles_reload":"2026-01-02T03:04:05.678Z","last_addresses_reload":null,"last_position_reload":"raw",
                  "enable_vehicles_sync":false,"enable_addresses_sync":true,"connection_status":false,"connection_message":"ok",
                  "metadata":{"flags":[true,2]},"sync_entities":[{"id":"one","total_items":4300000000,"future":"value"}],
                  "created_at":"2026-01-02T03:04:05Z","updated_at":"2026-01-02T04:04:05+01:00",
                  "future_field":{"when":"2026-01-02T03:04:05Z"}},
                 {"name":"second","id":0,"metadata":null,"sync_entities":null}]
                """;
            var rows = useAsync ? await manager.ListConnectionsAsync(2, 100) : manager.ListConnections(2, 100);
            AssertRequest("?page=2&per_page=100");
            Assert.That(rows.Length, Is.EqualTo(2));
            var row = rows[0];
            Assert.That(row.Id, Is.EqualTo(9007199254740993L));
            Assert.That(row.UserId, Is.EqualTo(3100000000L));
            Assert.That(row.RootMemberId, Is.EqualTo(3200000000L));
            Assert.That(row.Name, Is.EqualTo("alpha"));
            Assert.That(row.Vendor, Is.EqualTo("vendor"));
            Assert.That(row.Host, Is.EqualTo("vendor.invalid"));
            Assert.That(row.ApiKey, Is.EqualTo("synthetic-returned-key"));
            Assert.That(row.AccountId, Is.EqualTo("001"));
            Assert.That(row.Username, Is.EqualTo("test-user"));
            Assert.That(row.Password, Is.EqualTo("synthetic-password"));
            Assert.That(row.ConnectionToken, Is.EqualTo("synthetic-connection-token"));
            Assert.That(row.VendorId, Is.EqualTo(7));
            Assert.That(row.IsEnabled, Is.True);
            Assert.That(row.VehiclePositionRefreshRate, Is.EqualTo(8));
            Assert.That(row.MaxIdleTime, Is.EqualTo(9));
            Assert.That(row.SyncedVehiclesCount, Is.EqualTo(3));
            Assert.That(row.SyncedAddressesCount, Is.EqualTo(4));
            Assert.That(row.TotalVehiclesCount, Is.EqualTo(5));
            Assert.That(row.TotalAddressesCount, Is.EqualTo(6));
            Assert.That(row.LastVehiclesReload, Is.EqualTo("2026-01-02T03:04:05.678Z"));
            Assert.That(row.LastAddressesReload, Is.Null);
            Assert.That(row.LastPositionReload, Is.EqualTo("raw"));
            Assert.That(row.EnableVehiclesSync, Is.False);
            Assert.That(row.EnableAddressesSync, Is.True);
            Assert.That(row.ConnectionStatus, Is.False);
            Assert.That(row.ConnectionMessage, Is.EqualTo("ok"));
            Assert.That((bool)row.Metadata["flags"][0], Is.True);
            Assert.That((long)row.SyncEntities[0]["total_items"], Is.EqualTo(4300000000L));
            Assert.That((string)row.SyncEntities[0]["future"], Is.EqualTo("value"));
            Assert.That(row.CreatedAt, Is.EqualTo("2026-01-02T03:04:05Z"));
            Assert.That(row.UpdatedAt, Is.EqualTo("2026-01-02T04:04:05+01:00"));
            Assert.That(row.AdditionalProperties["future_field"]["when"].Type, Is.EqualTo(JTokenType.String));
            Assert.That(rows[1].Name, Is.EqualTo("second"));
            Assert.That(rows[1].Id, Is.Zero);
            Assert.That(rows[1].UserId, Is.Null);
            Assert.That(rows[1].IsEnabled, Is.Null);
            Assert.That(rows[1].Metadata, Is.Null);
            Assert.That(rows[1].SyncEntities, Is.Null);
            Assert.That(transport.LastContent.Disposed, Is.True);
        }

        [TestCase(null, null, "")]
        [TestCase(1L, null, "?page=1")]
        [TestCase(null, 1, "?per_page=1")]
        [TestCase(5000000000L, 100, "?page=5000000000&per_page=100")]
        public void IncludesOnlySuppliedPagination(long? page, int? perPage, string query)
        {
            Assert.That(manager.ListConnections(page, perPage), Is.Empty);
            AssertRequest(query);
        }

        [TestCase(0L, null)]
        [TestCase(-1L, 20)]
        [TestCase(null, 0)]
        [TestCase(1L, 101)]
        public void RejectsInvalidPaginationBeforeSending(long? page, int? perPage)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.ListConnections(page, perPage));
            Assert.That(transport.Calls, Is.Zero);
        }

        [TestCase(HttpStatusCode.Redirect)]
        [TestCase(HttpStatusCode.BadRequest)]
        [TestCase(HttpStatusCode.NotFound)]
        [TestCase(HttpStatusCode.NotAcceptable)]
        [TestCase(HttpStatusCode.InternalServerError)]
        [TestCase(HttpStatusCode.NoContent)]
        public void RejectsUnexpectedStatusAndCanReadAgain(HttpStatusCode status)
        {
            transport.Status = status;
            transport.Body = "sensitive-test-body";
            var error = Assert.Throws<HttpRequestException>(() => manager.ListConnections());
            Assert.That(error.Message, Is.EqualTo($"The telematics connections request returned HTTP {(int)status}."));
            Assert.That(transport.Calls, Is.EqualTo(1));
            Assert.That(transport.LastContent.Disposed, Is.True);
            transport.Status = HttpStatusCode.OK;
            transport.Body = "[]";
            Assert.That(manager.ListConnections(), Is.Empty);
            Assert.That(transport.Calls, Is.EqualTo(2));
        }

        [TestCase("{}")]
        [TestCase("null")]
        [TestCase("[null]")]
        [TestCase("[3]")]
        [TestCase("[] []")]
        [TestCase("[{\"id\":\"sensitive-test-value\"}]")]
        public void InvalidResponseIsReportedWithoutEchoingValues(string body)
        {
            transport.Body = body;
            var error = Assert.Throws<JsonSerializationException>(() => manager.ListConnections());
            Assert.That(error.Message, Is.EqualTo("Expected an array of telematics connection objects."));
            Assert.That(error.InnerException, Is.Null);
            Assert.That(transport.LastContent.Disposed, Is.True);
        }

        [TestCase(null)]
        [TestCase(" ")]
        [TestCase("synthetic\r\ninvalid")]
        public void InvalidCredentialIsRejectedBeforeSending(string apiKey)
        {
            Assert.Throws<ArgumentException>(() => new TelematicsConnectionListManagerV5(apiKey));
            Assert.That(transport.Calls, Is.Zero);
        }

        [Test]
        public void CallerCanCancel()
        {
            var cancelled = new CancellationToken(canceled: true);
            Assert.CatchAsync<OperationCanceledException>(async () => { await manager.ListConnectionsAsync(cancellationToken: cancelled); });
            Assert.That(transport.Calls, Is.Zero);
        }

        [Test]
        public async Task ExamplePrintsOnlyTheCount()
        {
            transport.Body = """[{"api_key":"synthetic-returned-key","password":"synthetic-password","connection_token":"synthetic-token"}]""";
            using (var output = new StringWriter())
            {
                await ListProductionConnectionsExample.RunAsync(Credential, output);
                Assert.That(output.ToString(), Is.EqualTo("1" + Environment.NewLine));
            }
            AssertRequest("");
        }

        private void AssertRequest(string query)
        {
            Assert.That(transport.Calls, Is.EqualTo(1));
            Assert.That(transport.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(transport.Uri.AbsoluteUri, Is.EqualTo(Endpoint + query));
            Assert.That(transport.Scheme, Is.EqualTo("Bearer"));
            Assert.That(transport.Parameter, Is.EqualTo(Credential));
            Assert.That(transport.Accept, Is.EqualTo("application/json"));
            Assert.That(transport.HadBody, Is.False);
            Assert.That(transport.AllowAutoRedirect, Is.False);
        }

        private sealed class Wrapper : DelegatingHandler
        {
            public Wrapper(HttpMessageHandler inner) : base(inner) { }
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public bool AllowAutoRedirect { get; set; } = true;
            public string Body { get; set; } = "[]";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Calls { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string Scheme { get; private set; }
            public string Parameter { get; private set; }
            public string Accept { get; private set; }
            public bool HadBody { get; private set; }
            public TrackedContent LastContent { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls++;
                Uri = request.RequestUri;
                Method = request.Method;
                Scheme = request.Headers.Authorization?.Scheme;
                Parameter = request.Headers.Authorization?.Parameter;
                Accept = request.Headers.Accept.ToString();
                HadBody = request.Content != null;
                LastContent = new TrackedContent(Body);
                var response = new HttpResponseMessage(Status) { Content = LastContent, ReasonPhrase = "synthetic-private-reason" };
                if (Status == HttpStatusCode.Redirect)
                    response.Headers.Location = new Uri("https://example.invalid/other");
                return Task.FromResult(response);
            }
        }

        private sealed class TrackedContent : StringContent
        {
            public TrackedContent(string body) : base(body, Encoding.UTF8, "application/json") { }
            public bool Disposed { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) Disposed = true;
                base.Dispose(disposing);
            }
        }
    }
}
