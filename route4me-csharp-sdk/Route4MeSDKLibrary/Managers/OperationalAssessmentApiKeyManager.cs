using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads the API keys visible to an authorized Operational Assessment session.</summary>
    public sealed class OperationalAssessmentApiKeyManager : IDisposable
    {
        private readonly OperationalAssessmentClient client;

        /// <param name="sessionToken">An OA session token sent in the x-auth-token header.</param>
        public OperationalAssessmentApiKeyManager(string sessionToken)
        {
            client = OperationalAssessmentClient.ForSessionToken(sessionToken);
        }

        /// <summary>Gets one page of key records. Treat the returned key values as credentials.</summary>
        public OperationalAssessmentApiKeyList GetApiKeys(long? offset = null, long? limit = null)
        {
            return GetApiKeysAsync(offset, limit).GetAwaiter().GetResult();
        }

        /// <summary>Gets one page of key records. Null pagination arguments use the service defaults.</summary>
        public Task<OperationalAssessmentApiKeyList> GetApiKeysAsync(long? offset = null, long? limit = null,
            CancellationToken cancellationToken = default)
        {
            if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
            if (limit < 0) throw new ArgumentOutOfRangeException(nameof(limit));

            var query = new List<string>(2);
            if (offset.HasValue) query.Add("offset=" + offset.Value.ToString(CultureInfo.InvariantCulture));
            if (limit.HasValue) query.Add("limit=" + limit.Value.ToString(CultureInfo.InvariantCulture));
            var resource = query.Count == 0 ? "api_keys" : "api_keys?" + string.Join("&", query);
            return client.ReadAsync<OperationalAssessmentApiKeyList>(resource, cancellationToken);
        }

        public void Dispose()
        {
            client.Dispose();
        }
    }
}
