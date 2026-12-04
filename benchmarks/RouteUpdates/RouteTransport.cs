using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK;
using Route4MeSDK.DataTypes;

using Route4MeSDKLibrary;

namespace Route4Me.RouteUpdateBenchmarks
{
    internal sealed class ExpectedWrite
    {
        internal ExpectedWrite(Address stop, JObject body)
        {
            Id = stop.RouteDestinationId;
            Body = body;
            var reply = new JObject
            {
                ["route_destination_id"] = stop.RouteDestinationId,
                ["address"] = stop.AddressString,
                ["alias"] = stop.Alias
            };
            Reply = Encoding.UTF8.GetBytes(reply.ToString(Formatting.None));
        }

        internal long? Id { get; }
        internal JObject Body { get; }
        internal byte[] Reply { get; }
    }

    // One active workload per standalone process, including clients cached by the SDK for this origin.
    internal sealed class RouteTransport : HttpMessageHandler
    {
        private static IReadOnlyList<ExpectedWrite> _writes;
        private static bool _verifyWire;
        internal static int RequestCount { get; private set; }

        internal static void Install() => Route4MeConfig.HttpMessageHandlerFactory = () => new RouteTransport();

        internal static void Begin(IReadOnlyList<ExpectedWrite> writes, bool verifyWire)
        {
            _writes = writes;
            _verifyWire = verifyWire;
            RequestCount = 0;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (RequestCount >= _writes.Count || request.Method != HttpMethod.Put ||
                request.RequestUri.GetLeftPart(UriPartial.Path) != R4MEInfrastructureSettings.GetAddress)
                throw new InvalidOperationException("Unexpected request in the route update workload.");

            var write = _writes[RequestCount++];
            if (_verifyWire)
            {
                var query = HttpUtility.ParseQueryString(request.RequestUri.Query);
                var expectedId = write.Id?.ToString(CultureInfo.InvariantCulture);
                if (query["route_id"] != RouteWorkload.RouteId || query["route_destination_id"] != expectedId ||
                    query["api_key"] != "fixture" || query.Count != (write.Id.HasValue ? 3 : 2))
                    throw new InvalidOperationException("The ordered address-update query changed.");
                var body = JObject.Parse(await request.Content.ReadAsStringAsync().ConfigureAwait(false));
                if (!JToken.DeepEquals(body, write.Body))
                    throw new InvalidOperationException($"Unexpected fixture body. Expected {write.Body}, received {body}.");
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new StreamContent(new MemoryStream(write.Reply, writable: false))
            };
        }
    }
}