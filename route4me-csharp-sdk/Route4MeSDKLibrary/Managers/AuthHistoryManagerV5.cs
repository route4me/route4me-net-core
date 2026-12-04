using System;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary.DataTypes.V5.AuthHistory;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads authentication-history API configuration using bearer authentication.</summary>
    public class AuthHistoryManagerV5 : Route4MeManagerBase
    {
        public AuthHistoryManagerV5(string apiKey) : base(apiKey)
        {
        }

        public AuthHistoryManagerV5(string apiKey, ILogger logger) : base(apiKey, logger)
        {
        }

        /// <summary>Gets the supported fields, search capabilities and pagination preferences.</summary>
        /// <param name="resultResponse">The existing SDK transport or parsing error, if any.</param>
        public AuthHistoryConfigurationResponse GetApiConfiguration(out ResultResponse resultResponse)
        {
            return GetJsonObjectFromAPI<AuthHistoryConfigurationResponse>(new GenericParameters(),
                R4MEInfrastructureSettingsV5.AuthHistoryApiConfig, HttpMethodType.Get, out resultResponse);
        }

        /// <summary>Gets authentication-history API configuration asynchronously.</summary>
        public Task<Tuple<AuthHistoryConfigurationResponse, ResultResponse>> GetApiConfigurationAsync()
        {
            return GetJsonObjectFromAPIAsync<AuthHistoryConfigurationResponse>(new GenericParameters(),
                R4MEInfrastructureSettingsV5.AuthHistoryApiConfig, HttpMethodType.Get);
        }
    }
}