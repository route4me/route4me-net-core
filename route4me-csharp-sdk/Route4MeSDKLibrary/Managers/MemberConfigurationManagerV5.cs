using System;
using System.Threading.Tasks;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>
    /// Reads member configuration settings through the documented V5 web API resource.
    /// </summary>
    public sealed class MemberConfigurationManagerV5 : Route4MeManagerBase
    {
        /// <summary>Creates a manager using the supplied bearer credential.</summary>
        /// <param name="apiKey">The credential used by the existing V5 authentication transport.</param>
        public MemberConfigurationManagerV5(string apiKey) : base(apiKey)
        {
        }

        /// <summary>Gets configuration settings with optional mcs and config_key filters.</summary>
        /// <param name="parameters">Optional query parameters; null requests the unfiltered resource.</param>
        /// <param name="resultResponse">The SDK failure response, if any.</param>
        /// <returns>The unchanged IndexResponse envelope, including Result and potentially sensitive configuration data.</returns>
        public MemberConfigurationSettingsResponse GetMemberConfigurationSettings(MemberConfigurationSettingsParameters parameters, out ResultResponse resultResponse)
        {
            return GetJsonObjectFromAPI<MemberConfigurationSettingsResponse>(parameters ?? new MemberConfigurationSettingsParameters(),
                R4MEInfrastructureSettingsV5.MemberConfigurationSettings,
                HttpMethodType.Get,
                out resultResponse);
        }

        /// <summary>Gets configuration settings asynchronously with optional mcs and config_key filters.</summary>
        /// <param name="parameters">Optional query parameters; null requests the unfiltered resource.</param>
        /// <returns>The unchanged IndexResponse envelope and SDK failure response, if any.</returns>
        public Task<Tuple<MemberConfigurationSettingsResponse, ResultResponse>> GetMemberConfigurationSettingsAsync(MemberConfigurationSettingsParameters parameters = null)
        {
            return GetJsonObjectFromAPIAsync<MemberConfigurationSettingsResponse>(parameters ?? new MemberConfigurationSettingsParameters(),
                R4MEInfrastructureSettingsV5.MemberConfigurationSettings,
                HttpMethodType.Get);
        }
    }
}