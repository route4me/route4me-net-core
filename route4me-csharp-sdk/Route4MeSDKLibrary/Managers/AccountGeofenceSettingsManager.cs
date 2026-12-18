using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Updates geofence settings on the main Route4Me account service.</summary>
    public sealed class AccountGeofenceSettingsManager : IDisposable
    {
        private readonly string resource;
        private readonly HttpClient client;

        public AccountGeofenceSettingsManager(string route4MeApiKey)
        {
            if (string.IsNullOrWhiteSpace(route4MeApiKey))
                throw new ArgumentException("A Route4Me account API key is required.", nameof(route4MeApiKey));
            resource = "https://api.route4me.com/actions/myAccount_settings_action.php?api_key=" + Uri.EscapeDataString(route4MeApiKey);
            client = AccountHttpClient.Create();
        }

        /// <summary>Posts the three geofence fields and returns the service response bytes, including an empty response.</summary>
        public byte[] UpdateGeofenceSettings(string geofenceType, string geofenceSize, string timeOnSite)
            => UpdateGeofenceSettingsAsync(geofenceType, geofenceSize, timeOnSite).GetAwaiter().GetResult();

        public async Task<byte[]> UpdateGeofenceSettingsAsync(string geofenceType, string geofenceSize, string timeOnSite,
            CancellationToken cancellationToken = default)
        {
            if (geofenceType == null) throw new ArgumentNullException(nameof(geofenceType));
            if (geofenceSize == null) throw new ArgumentNullException(nameof(geofenceSize));
            if (timeOnSite == null) throw new ArgumentNullException(nameof(timeOnSite));
            using (var form = new MultipartFormDataContent())
            {
                form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(geofenceType)), "geofence_type");
                form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(geofenceSize)), "geofence_size");
                form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(timeOnSite)), "geofence_time_on_site");
                using (var response = await client.PostAsync(resource, form, cancellationToken).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                }
            }
        }

        public void Dispose() => client.Dispose();
    }
}
