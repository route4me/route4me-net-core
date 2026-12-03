using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using NUnit.Framework;

using Route4MeSDK.DataTypes;
using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    // The separate test host keeps the SDK's per-host client cache isolated from integration tests.
    [NonParallelizable]
    public partial class AddressBookContactUpdateValidationTests
    {
        private readonly RecordingHandler _handler = new RecordingHandler();
        private Func<HttpMessageHandler> _previousFactory;

        [OneTimeSetUp]
        public void InstallTransport()
        {
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
        }

        [OneTimeTearDown]
        public void RestoreTransport()
        {
            Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
        }

        [SetUp]
        public void ClearRequests() => _handler.Requests.Clear();

        [TestCase(false, TestName = "SelectedFieldsProduceSynchronousPut")]
        [TestCase(true, TestName = "SelectedFieldsProduceAsynchronousPut")]
        public async Task SelectedFieldsProducePut(bool useAsync)
        {
            var contact = new AddressBookContact { AddressId = 123, FirstName = "Updated", LastName = "Omitted" };
            var fields = new List<string> { nameof(AddressBookContact.FirstName) };

#pragma warning disable CS0618 // These V4 overloads remain available to existing clients.
            if (useAsync)
                await _manager.UpdateAddressBookContactAsync(contact, fields);
            else
                _manager.UpdateAddressBookContact(contact, fields, out _);
#pragma warning restore CS0618

            Assert.That(_handler.Requests, Has.Count.EqualTo(1));
            var request = _handler.Requests[0];
            Assert.That(request.Method, Is.EqualTo(HttpMethod.Put));
            Assert.That(request.Uri.AbsolutePath, Is.EqualTo("/api.v4/address_book.php"));
            Assert.That(HttpUtility.ParseQueryString(request.Uri.Query).GetValues("address_id"), Is.EqualTo(new[] { "123" }));
            using var json = JsonDocument.Parse(request.Body);
            Assert.That(json.RootElement.GetProperty("address_id").GetInt64(), Is.EqualTo(123));
            Assert.That(json.RootElement.GetProperty("first_name").GetString(), Is.EqualTo("Updated"));
            Assert.That(json.RootElement.TryGetProperty("last_name", out _), Is.False);
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public List<(HttpMethod Method, Uri Uri, string Body)> Requests { get; } = new List<(HttpMethod, Uri, string)>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add((request.Method, request.RequestUri, await request.Content.ReadAsStringAsync().ConfigureAwait(false)));
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"address_id\":123}", Encoding.UTF8, "application/json")
                };
            }
        }
    }
}
