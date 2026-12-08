using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads member devices, telematics connections and paged draws from Operational Assessment.</summary>
    public sealed class OperationalAssessmentDeviceManager : IDisposable
    {
        private readonly HttpClient client;
        private readonly string queryKey;
        private static readonly JsonSerializerSettings JsonSettings =
            new JsonSerializerSettings { DateParseHandling = DateParseHandling.None };

        public OperationalAssessmentDeviceManager(string operationalAssessmentApiKey)
        {
            if (string.IsNullOrWhiteSpace(operationalAssessmentApiKey))
                throw new ArgumentException("An Operational Assessment API key is required.", nameof(operationalAssessmentApiKey));

            queryKey = Uri.EscapeDataString(operationalAssessmentApiKey);
            var handler = Route4MeConfig.HttpMessageHandlerFactory?.Invoke()
                ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };
            client = new HttpClient(handler) { Timeout = Route4MeConfig.HttpTimeout };
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        /// <summary>Reads one page of devices across members.</summary>
        public JObject ListUserMemberDevices(OperationalAssessmentDeviceListFilters filters = null, long? memberId = null)
        {
            return ListUserMemberDevicesAsync(filters, memberId).GetAwaiter().GetResult();
        }

        /// <summary>Reads one page of devices across members.</summary>
        public Task<JObject> ListUserMemberDevicesAsync(OperationalAssessmentDeviceListFilters filters = null, long? memberId = null,
            CancellationToken cancellationToken = default)
        {
            return ReadDataAsync(DeviceQuery("user/members/devices", filters, filters, memberId), JTokenType.Array, cancellationToken);
        }

        /// <summary>Reads one page of devices for a member.</summary>
        public JObject ListMemberDevices(long memberId, OperationalAssessmentDeviceListFilters filters = null)
        {
            return ListMemberDevicesAsync(memberId, filters).GetAwaiter().GetResult();
        }

        /// <summary>Reads one page of devices for a member.</summary>
        public Task<JObject> ListMemberDevicesAsync(long memberId, OperationalAssessmentDeviceListFilters filters = null,
            CancellationToken cancellationToken = default)
        {
            return ReadDataAsync(DeviceQuery("user/members/" + Number(memberId) + "/devices", filters, filters), JTokenType.Array, cancellationToken);
        }

        /// <summary>Reads one device and its data array.</summary>
        public JObject GetUserMemberDevice(string deviceId, OperationalAssessmentDeviceFilters filters = null)
        {
            return GetUserMemberDeviceAsync(deviceId, filters).GetAwaiter().GetResult();
        }

        /// <summary>Reads one device and its data array.</summary>
        public Task<JObject> GetUserMemberDeviceAsync(string deviceId, OperationalAssessmentDeviceFilters filters = null,
            CancellationToken cancellationToken = default)
        {
            return ReadDataAsync(DeviceQuery(DevicePath(deviceId), filters), JTokenType.Array, cancellationToken);
        }

        /// <summary>Reads the device’s track as the published top-level array.</summary>
        public JArray GetMemberDeviceTrack(string deviceId)
        {
            return GetMemberDeviceTrackAsync(deviceId).GetAwaiter().GetResult();
        }

        /// <summary>Reads the device’s track as the published top-level array.</summary>
        public Task<JArray> GetMemberDeviceTrackAsync(string deviceId,
            CancellationToken cancellationToken = default)
        {
            return SendAsync<JArray>(DevicePath(deviceId) + "/track", cancellationToken);
        }

        /// <summary>Reads a stop using its original timestamp path segment.</summary>
        public JObject GetMemberDeviceStop(string deviceId, string timestamp)
        {
            return GetMemberDeviceStopAsync(deviceId, timestamp).GetAwaiter().GetResult();
        }

        /// <summary>Reads a stop using its original timestamp path segment.</summary>
        public Task<JObject> GetMemberDeviceStopAsync(string deviceId, string timestamp,
            CancellationToken cancellationToken = default)
        {
            return ReadDataAsync(DevicePath(deviceId) + "/stops/" + Segment(timestamp, nameof(timestamp)), JTokenType.Object, cancellationToken);
        }

        /// <summary>Reads one page of OA telematics connections.</summary>
        public JObject ListTelematicsConnections(long? offset = null, long? limit = null)
        {
            return ListTelematicsConnectionsAsync(offset, limit).GetAwaiter().GetResult();
        }

        /// <summary>Reads one page of OA telematics connections.</summary>
        public Task<JObject> ListTelematicsConnectionsAsync(long? offset = null, long? limit = null,
            CancellationToken cancellationToken = default)
        {
            return ReadDataAsync(ConnectionListPath(offset, limit), JTokenType.Array, cancellationToken);
        }

        /// <summary>Reads one connection for the specified participant.</summary>
        public JObject GetParticipantTelematicsConnection(string participantId, string connectionId)
        {
            return GetParticipantTelematicsConnectionAsync(participantId, connectionId).GetAwaiter().GetResult();
        }

        /// <summary>Reads one connection for the specified participant.</summary>
        public Task<JObject> GetParticipantTelematicsConnectionAsync(string participantId, string connectionId,
            CancellationToken cancellationToken = default)
        {
            return ReadDataAsync("user/participants/" + Segment(participantId, nameof(participantId)) + "/telematics-connection/" + Segment(connectionId, nameof(connectionId)), JTokenType.Object, cancellationToken);
        }

        /// <summary>Requests a page of telematics connections using multipart draw fields.</summary>
        public JObject DrawTelematicsConnections(long start, long length, long draw)
        {
            return DrawTelematicsConnectionsAsync(start, length, draw).GetAwaiter().GetResult();
        }

        /// <summary>Requests a page of telematics connections using multipart draw fields.</summary>
        public Task<JObject> DrawTelematicsConnectionsAsync(long start, long length, long draw,
            CancellationToken cancellationToken = default)
        {
            return DrawAsync("user/telematics-connections", start, length, draw, cancellationToken);
        }

        /// <summary>Requests a plain participant page using multipart draw fields.</summary>
        public JObject DrawParticipantsPlain(long start, long length, long draw)
        {
            return DrawParticipantsPlainAsync(start, length, draw).GetAwaiter().GetResult();
        }

        /// <summary>Requests a plain participant page using multipart draw fields.</summary>
        public Task<JObject> DrawParticipantsPlainAsync(long start, long length, long draw,
            CancellationToken cancellationToken = default)
        {
            return DrawAsync("user/participants/plain", start, length, draw, cancellationToken);
        }

        private async Task<JObject> ReadDataAsync(string resource, JTokenType shape, CancellationToken token)
        {
            var result = await SendAsync<JObject>(resource, token).ConfigureAwait(false);
            return RequireData(result, shape);
        }

        private async Task<T> SendAsync<T>(string resource, CancellationToken token, HttpContent form = null) where T : class
        {
            var url = "https://oa.route4me.com/api/v1/" + resource + (resource.Contains("?") ? "&" : "?") + "api_key=" + queryKey;
            using (var request = new HttpRequestMessage(form == null ? HttpMethod.Get : HttpMethod.Post, url) { Content = form })
            using (var response = await client.SendAsync(request, token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return JsonConvert.DeserializeObject<T>(json, JsonSettings)
                    ?? throw new JsonSerializationException("Expected an OA device or telematics response.");
            }
        }

        private static JObject RequireData(JObject result, JTokenType shape)
        {
            if (result["error"]?.Type == JTokenType.String || result["errors"] != null || result["data"]?.Type != shape)
                throw new JsonSerializationException("Unexpected OA device or telematics response.");
            return result;
        }

        private async Task<JObject> DrawAsync(string resource, long start, long length, long draw, CancellationToken token)
        {
            using (var form = new MultipartFormDataContent())
            {
                form.Add(new StringContent(Number(start)), "start");
                form.Add(new StringContent(Number(length)), "length");
                form.Add(new StringContent(Number(draw)), "draw");
                var result = await SendAsync<JObject>(resource, token, form).ConfigureAwait(false);
                RequireData(result, JTokenType.Array);
                foreach (var name in new[] { "recordsTotal", "recordsFiltered", "draw" })
                    if (result[name] != null && result[name].Type != JTokenType.Integer)
                        throw new JsonSerializationException("Expected an integer OA draw count.");
                return result;
            }
        }

        private static string DevicePath(string deviceId) => "user/members/devices/" + Segment(deviceId, nameof(deviceId));

        private static string Segment(string value, string name)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "." || value == "..")
                throw new ArgumentException("A resource identifier is required.", name);
            return Uri.EscapeDataString(value);
        }

        private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

        private static void Add(List<string> query, string name, long? value)
        {
            if (value.HasValue) query.Add(name + "=" + Number(value.Value));
        }

        private static string ConnectionListPath(long? offset, long? limit)
        {
            var query = new List<string>();
            Add(query, "offset", offset);
            Add(query, "limit", limit);
            return WithQuery("user/telematics-connections", query);
        }

        private static string DeviceQuery(string path, OperationalAssessmentDeviceFilters filters,
            OperationalAssessmentDeviceListFilters list = null, long? memberId = null)
        {
            var query = new List<string>();
            Add(query, "member_id", memberId);
            Add(query, "offset", filters?.Offset);
            Add(query, "limit", list?.Limit);
            if (list?.Search != null) query.Add("search=" + Uri.EscapeDataString(list.Search));
            Add(query, "created_time_from_ts", filters?.CreatedTimeFromTs);
            Add(query, "created_time_trim_ts", filters?.CreatedTimeTrimTs);
            Add(query, "last_moved_at_from_ts", filters?.LastMovedAtFromTs);
            Add(query, "last_moved_at_trim_ts", filters?.LastMovedAtTrimTs);
            Add(query, "last_position_received_from_ts", filters?.LastPositionReceivedFromTs);
            Add(query, "last_position_received_trim_ts", filters?.LastPositionReceivedTrimTs);
            return WithQuery(path, query);
        }

        private static string WithQuery(string path, List<string> query) =>
            query.Count == 0 ? path : path + "?" + string.Join("&", query);

        public void Dispose() => client.Dispose();
    }
}
