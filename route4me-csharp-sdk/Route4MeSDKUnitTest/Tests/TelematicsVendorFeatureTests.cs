using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.Examples;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class TelematicsVendorFeatureTests
    {
        private const string Origin = "https://telematics.route4me.com";
        private const string VendorFields = "\"id\":\"55\",\"name\":\"Fixture vendor\",\"slug\":\"fixture\",\"description\":\"Catalog description\",\"logo_url\":\"https://example.invalid/logo\",\"website_url\":\"https://example.invalid/\",\"api_docs_url\":\"https://example.invalid/docs\",\"is_integrated\":\"1\",\"size\":\"global\"";
        private const string FeatureData = "[{\"id\":\"7\",\"name\":\"Location & history\",\"slug\":\"location-history\",\"feature_group\":\"Tracking\",\"future_field\":{\"enabled\":true}},{\"id\":\"8\",\"name\":\"2026-12-04T08:30:00+01:00\",\"slug\":\"date-text\",\"feature_group\":\"Reporting\"}]";
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private Func<HttpMessageHandler> _previousFactory;
        private VendorHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new VendorHandler();
            lock (_cacheLock)
            {
                _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
                _previousClient = _clients[Origin];
                _clients.Remove(Origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _clients[Origin];
                _clients.Remove(Origin);
                if (_previousClient != null) _clients.Add(Origin, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
            }

            _handler.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task SearchPreservesFeatureData(bool asynchronous)
        {
            _handler.Body = Envelope(",\"features\":" + FeatureData);
            var result = await Request(asynchronous);
            Assert.That(result.Item2, Is.Empty);
            AssertOldFields(result.Item1.Vendors.Single());
            AssertFeatures(result.Item1.Vendors.Single());
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task CatalogPreservesFeatureData(bool asynchronous)
        {
            _handler.Body = Envelope(",\"features\":" + FeatureData);
            var result = await Request(asynchronous, true);
            Assert.That(result.Item2, Is.Empty);
            AssertOldFields(result.Item1.Vendors.Single());
            AssertFeatures(result.Item1.Vendors.Single());
        }

        [TestCase("missing", false, TestName = "Optional_missing_false")]
        [TestCase("missing", true, TestName = "Optional_missing_true")]
        [TestCase("null", false, TestName = "Optional_null_false")]
        [TestCase("null", true, TestName = "Optional_null_true")]
        [TestCase("empty", false, TestName = "Optional_empty_false")]
        [TestCase("empty", true, TestName = "Optional_empty_true")]
        [TestCase("null-entry", false, TestName = "Optional_null-entry_false")]
        [TestCase("null-entry", true, TestName = "Optional_null-entry_true")]
        public async Task OptionalFeaturesRemainDistinct(string shape, bool asynchronous)
        {
            var suffix = shape == "missing" ? "" : ",\"features\":" +
                (shape == "null" ? "null" : shape == "empty" ? "[]" : "[null]");
            _handler.Body = Envelope(suffix);
            var result = await Request(asynchronous);
            Assert.That(result.Item2, Is.Empty);
            var vendor = result.Item1.Vendors.Single();
            AssertOldFields(vendor);
            var features = Features(vendor);
            if (shape == "missing" || shape == "null") Assert.That(features, Is.Null);
            else if (shape == "empty") Assert.That(features, Is.Not.Null.And.Empty);
            else Assert.That(features, Is.EqualTo(new TelematicsVendorFeature[] { null }));
        }

        [TestCase("{}", false, TestName = "Envelope_0_false")]
        [TestCase("{}", true, TestName = "Envelope_0_true")]
        [TestCase("{\"vendors\":null}", false, TestName = "Envelope_1_false")]
        [TestCase("{\"vendors\":null}", true, TestName = "Envelope_1_true")]
        [TestCase("{\"vendors\":[]}", false, TestName = "Envelope_2_false")]
        [TestCase("{\"vendors\":[]}", true, TestName = "Envelope_2_true")]
        [TestCase("null", false, TestName = "Envelope_3_false")]
        [TestCase("null", true, TestName = "Envelope_3_true")]
        public async Task ExistingEnvelopeShapesRemainUnchanged(string body, bool asynchronous)
        {
            _handler.Body = body;
            var result = await Request(asynchronous);
            Assert.That(result.Item2, Is.Empty);
            if (body == "null") Assert.That(result.Item1, Is.Null);
            else if (body.Contains("[]")) Assert.That(result.Item1.Vendors, Is.Not.Null.And.Empty);
            else Assert.That(result.Item1.Vendors, Is.Null);
        }

        [TestCase(400, false)]
        [TestCase(400, true)]
        [TestCase(503, false)]
        [TestCase(503, true)]
        public async Task HttpFailuresDoNotReturnSuccessShapedData(int status, bool asynchronous)
        {
            _handler.Status = (HttpStatusCode)status;
            _handler.Body = Envelope(",\"features\":" + FeatureData);
            var result = await Request(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Empty.And.Contains(status.ToString()));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task MalformedJsonRetainsErrorResult(bool asynchronous)
        {
            _handler.Body = "{invalid";
            var result = await Request(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task SearchPreservesQueryAndOldFields(bool asynchronous)
        {
            _handler.Body = Envelope("");
            var parameters = new TelematicsVendorParameters
            {
                Vendors = "55,56,57",
                VendorID = 55,
                IsIntegrated = 0,
                Page = 2,
                PerPage = 3,
                Country = "US",
                Feature = "location-history",
                Search = "A & B + /?"
            };
            parameters.ParametersCollection.Add("custom", "first");
            parameters.ParametersCollection.Add("custom", "second");
            var result = await Request(asynchronous, false, parameters);
            Assert.That(result.Item2, Is.Empty);
            AssertOldFields(result.Item1.Vendors.Single());
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["vendors"], Is.EqualTo(parameters.Vendors));
            Assert.That(query["vendor_id"], Is.EqualTo("55"));
            Assert.That(query["is_integrated"], Is.EqualTo("0"));
            Assert.That(query["page"], Is.EqualTo("2"));
            Assert.That(query["per_page"], Is.EqualTo("3"));
            Assert.That(query["country"], Is.EqualTo("US"));
            Assert.That(query["feature"], Is.EqualTo("location-history"));
            Assert.That(query["s"], Is.EqualTo(parameters.Search));
            Assert.That(query["custom"], Is.EqualTo("first,second"));
            Assert.That(parameters.ParametersCollection.GetValues("custom"), Is.EqualTo(new[] { "first", "second" }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void UnsetFeaturesPreserveExistingSerialization(bool newtonsoft)
        {
            var vendor = new TelematicsVendors { ID = "55", Name = "Fixture vendor" };
            var json = newtonsoft ? R4MeUtils.SerializeObjectToJson(vendor, true) : R4MeUtils.SerializeObjectToJson(vendor);
            Assert.That(JObject.Parse(json).Properties().Select(property => property.Name), Is.EquivalentTo(new[] { "id", "name" }));
        }

        [Test]
        public void FeatureMetadataMatchesExistingRichVendor()
        {
            var added = typeof(TelematicsVendors).GetProperty(nameof(TelematicsVendors.Features));
            var existing = typeof(TelematicsVendor).GetProperty(nameof(TelematicsVendor.Features));
            Assert.That(added.PropertyType, Is.EqualTo(existing.PropertyType));
            var addedMember = added.GetCustomAttribute<DataMemberAttribute>();
            var existingMember = existing.GetCustomAttribute<DataMemberAttribute>();
            Assert.That(addedMember.Name, Is.EqualTo(existingMember.Name));
            Assert.That(addedMember.EmitDefaultValue, Is.EqualTo(existingMember.EmitDefaultValue));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void ExistingExamplePrintsSuppliedFeatureData(int scenario)
        {
            var bodies = new[]
            {
                Envelope(",\"features\":" + FeatureData), Envelope(""), Envelope(",\"features\":[]"),
                "{}", Envelope(",\"features\":" + FeatureData), "{\"vendors\":[]}"
            };
            var expected = new[]
            {
                "Location & history (Tracking)", "Feature data unavailable.", "No features returned.",
                "Vendor data unavailable.", "Unable to compare vendors.", "No vendors returned."
            };
            _handler.Body = bodies[scenario];
            if (scenario == 4) _handler.Status = HttpStatusCode.BadRequest;
            var original = Console.Out;
            using (var output = new StringWriter())
            {
                try
                {
                    Console.SetOut(output);
                    new Route4MeExamples { ActualApiKey = "fixture-account-key" }.VendorsComparison();
                }
                finally
                {
                    Console.SetOut(original);
                }

                Assert.That(output.ToString(), Does.Contain(expected[scenario]).And.Not.Contain("fixture-account-key"));
                if (scenario == 0) Assert.That(output.ToString(), Does.Contain("2026-12-04T08:30:00+01:00 (Reporting)"));
                if (scenario == 4) Assert.That(output.ToString(), Does.Not.Contain("Fixture vendor"));
            }

            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.TelematicsVendorsHost));
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["vendors"], Is.EqualTo("55,56,57"));
        }

        private async Task<Tuple<TelematicsVendorsResponse, string>> Request(bool asynchronous, bool catalog = false,
            TelematicsVendorParameters parameters = null)
        {
            var manager = new Route4MeManager("fixture-account-key");
            parameters = parameters ?? new TelematicsVendorParameters { Vendors = "55,56,57" };
            Tuple<TelematicsVendorsResponse, string> result;
            if (asynchronous)
                result = catalog ? await manager.GetAllTelematicsVendorsAsync(parameters) : await manager.SearchTelematicsVendorsAsync(parameters);
            else
            {
                string error;
                var response = catalog ? manager.GetAllTelematicsVendors(parameters, out error) : manager.SearchTelematicsVendors(parameters, out error);
                result = Tuple.Create(response, error);
            }

            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.TelematicsVendorsHost));
            Assert.That(_handler.HasBody, Is.False);
            Assert.That(_handler.HasAuthorization, Is.False);
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["api_key"], Is.EqualTo("fixture-account-key"));
            return result;
        }

        private static string Envelope(string suffix) => "{\"vendors\":[{" + VendorFields + suffix + "}],\"future_root\":true}";

        // Reflection lets the same hosted fixture demonstrate the missing field on the unchanged model.
        private static TelematicsVendorFeature[] Features(TelematicsVendors vendor) =>
            (TelematicsVendorFeature[])typeof(TelematicsVendors).GetProperty("Features")?.GetValue(vendor);

        private static void AssertFeatures(TelematicsVendors vendor)
        {
            var features = Features(vendor);
            Assert.That(features, Is.Not.Null.And.Length.EqualTo(2));
            Assert.That(features[0].ID, Is.EqualTo("7"));
            Assert.That(features[0].Name, Is.EqualTo("Location & history"));
            Assert.That(features[0].Slug, Is.EqualTo("location-history"));
            Assert.That(features[0].FeatureGroup, Is.EqualTo("Tracking"));
            Assert.That(features[1].Name, Is.EqualTo("2026-12-04T08:30:00+01:00"));
        }

        private static void AssertOldFields(TelematicsVendors vendor)
        {
            Assert.That(vendor.ID, Is.EqualTo("55"));
            Assert.That(vendor.Name, Is.EqualTo("Fixture vendor"));
            Assert.That(vendor.Slug, Is.EqualTo("fixture"));
            Assert.That(vendor.Description, Is.EqualTo("Catalog description"));
            Assert.That(vendor.LogoURL, Is.EqualTo("https://example.invalid/logo"));
            Assert.That(vendor.WebsiteURL, Is.EqualTo("https://example.invalid/"));
            Assert.That(vendor.ApiDocsURL, Is.EqualTo("https://example.invalid/docs"));
            Assert.That(vendor.IsIntegrated, Is.EqualTo("1"));
            Assert.That(vendor.Size, Is.EqualTo("global"));
        }

        private sealed class VendorHandler : HttpMessageHandler
        {
            public string Body = "{}";
            public HttpStatusCode Status = HttpStatusCode.OK;
            public int Count;
            public Uri Uri;
            public HttpMethod Method;
            public bool HasBody;
            public bool HasAuthorization;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Uri = request.RequestUri;
                Method = request.Method;
                HasBody = request.Content != null;
                HasAuthorization = request.Headers.Authorization != null || request.Headers.Contains("x-api-key");
                return Task.FromResult(new HttpResponseMessage(Status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Body))),
                    RequestMessage = request
                });
            }
        }
    }
}

namespace Route4MeSDK.Examples
{
    // The linked example normally receives this field from ExamplesInfrastructure.
    // Supply only its configuration field here; all example and SDK behavior is compiled unchanged.
    public sealed partial class Route4MeExamples
    {
        public string ActualApiKey;
    }
}