using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads the administrators, vendors and participants in the Operational Assessment user directory.</summary>
    public sealed class OperationalAssessmentDirectoryManager : IDisposable
    {
        private readonly OperationalAssessmentClient client;

        /// <summary>Creates a directory manager using an OA administrator's API key.</summary>
        public OperationalAssessmentDirectoryManager(string operationalAssessmentApiKey)
        {
            client = new OperationalAssessmentClient(operationalAssessmentApiKey);
        }

        /// <summary>Reads administrators and returns the complete response envelope.</summary>
        public JObject GetAdmins()
        {
            return GetAdminsAsync().GetAwaiter().GetResult();
        }

        /// <summary>Asynchronously reads administrators and returns the complete response envelope.</summary>
        public Task<JObject> GetAdminsAsync(CancellationToken cancellationToken = default)
        {
            return ReadAsync("user/admins", JTokenType.Array, cancellationToken);
        }

        /// <summary>Reads active administrators and returns the complete response envelope.</summary>
        public JObject GetActiveAdmins()
        {
            return GetActiveAdminsAsync().GetAwaiter().GetResult();
        }

        /// <summary>Asynchronously reads active administrators and returns the complete response envelope.</summary>
        public Task<JObject> GetActiveAdminsAsync(CancellationToken cancellationToken = default)
        {
            return ReadAsync("user/admins/active", JTokenType.Array, cancellationToken);
        }

        /// <summary>Reads an administrator and returns the complete response envelope.</summary>
        public JObject GetAdmin(string id)
        {
            return GetAdminAsync(id).GetAwaiter().GetResult();
        }

        /// <summary>Asynchronously reads an administrator and returns the complete response envelope.</summary>
        public Task<JObject> GetAdminAsync(string id, CancellationToken cancellationToken = default)
        {
            return ReadAsync("user/admins/" + EncodeId(id), JTokenType.Object, cancellationToken);
        }

        /// <summary>Reads vendors and returns the complete response envelope.</summary>
        public JObject GetVendors()
        {
            return GetVendorsAsync().GetAwaiter().GetResult();
        }

        /// <summary>Asynchronously reads vendors and returns the complete response envelope.</summary>
        public Task<JObject> GetVendorsAsync(CancellationToken cancellationToken = default)
        {
            return ReadAsync("user/vendors", JTokenType.Array, cancellationToken);
        }

        /// <summary>Reads active vendors and returns the complete response envelope.</summary>
        public JObject GetActiveVendors()
        {
            return GetActiveVendorsAsync().GetAwaiter().GetResult();
        }

        /// <summary>Asynchronously reads active vendors and returns the complete response envelope.</summary>
        public Task<JObject> GetActiveVendorsAsync(CancellationToken cancellationToken = default)
        {
            return ReadAsync("user/vendors/active", JTokenType.Array, cancellationToken);
        }

        /// <summary>Reads a vendor and returns the complete response envelope.</summary>
        public JObject GetVendor(string id)
        {
            return GetVendorAsync(id).GetAwaiter().GetResult();
        }

        /// <summary>Asynchronously reads a vendor and returns the complete response envelope.</summary>
        public Task<JObject> GetVendorAsync(string id, CancellationToken cancellationToken = default)
        {
            return ReadAsync("user/vendors/" + EncodeId(id), JTokenType.Object, cancellationToken);
        }

        /// <summary>Reads inactive participants and returns the complete response envelope.</summary>
        public JObject GetInactiveParticipants()
        {
            return GetInactiveParticipantsAsync().GetAwaiter().GetResult();
        }

        /// <summary>Asynchronously reads inactive participants and returns the complete response envelope.</summary>
        public Task<JObject> GetInactiveParticipantsAsync(CancellationToken cancellationToken = default)
        {
            return ReadAsync("user/participants/non-active", JTokenType.Array, cancellationToken);
        }

        /// <summary>Reads plain participants and returns the complete response envelope.</summary>
        public JObject GetPlainParticipants(long? offset = null, long? limit = null)
        {
            return GetPlainParticipantsAsync(offset, limit).GetAwaiter().GetResult();
        }

        /// <summary>Asynchronously reads plain participants and returns the complete response envelope.</summary>
        public Task<JObject> GetPlainParticipantsAsync(long? offset = null, long? limit = null, CancellationToken cancellationToken = default)
        {
            return ReadAsync(PlainParticipantsResource(offset, limit), JTokenType.Array, cancellationToken);
        }

        /// <summary>Reads a participant and returns the complete response envelope.</summary>
        public JObject GetParticipant(string id)
        {
            return GetParticipantAsync(id).GetAwaiter().GetResult();
        }

        /// <summary>Asynchronously reads a participant and returns the complete response envelope.</summary>
        public Task<JObject> GetParticipantAsync(string id, CancellationToken cancellationToken = default)
        {
            return ReadAsync("user/participants/" + EncodeId(id), JTokenType.Object, cancellationToken);
        }

        private async Task<JObject> ReadAsync(string resource, JTokenType dataType, CancellationToken cancellationToken)
        {
            var response = await client.ReadAsync<JObject>(resource, cancellationToken).ConfigureAwait(false);
            if (response.Property("errors") != null || response.Property("error") != null)
                throw new JsonSerializationException("The Operational Assessment directory returned an error.");
            if (response["data"]?.Type != dataType)
                throw new JsonSerializationException("Unexpected Operational Assessment directory response.");
            return response;
        }

        private static string EncodeId(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id == "." || id == "..")
                throw new ArgumentException("An Operational Assessment directory ID is required.", nameof(id));
            return Uri.EscapeDataString(id);
        }

        private static string PlainParticipantsResource(long? offset, long? limit)
        {
            const string path = "user/participants/plain";
            if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
            if (limit < 0) throw new ArgumentOutOfRangeException(nameof(limit));
            var query = new List<string>();
            if (offset.HasValue) query.Add("offset=" + offset.Value.ToString(CultureInfo.InvariantCulture));
            if (limit.HasValue) query.Add("limit=" + limit.Value.ToString(CultureInfo.InvariantCulture));
            return query.Count == 0 ? path : path + "?" + string.Join("&", query);
        }

        /// <summary>Releases the directory's HTTP client and handler.</summary>
        public void Dispose()
        {
            client.Dispose();
        }
    }
}
