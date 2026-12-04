using System;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.Territories;
using Route4MeSDKLibrary.QueryTypes.V5.Territories;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads the V5 territories collection using bearer authentication.</summary>
    public class TerritoryManagerV5 : Route4MeManagerBase
    {
        public TerritoryManagerV5(string apiKey) : base(apiKey)
        {
        }

        public TerritoryManagerV5(string apiKey, ILogger logger) : base(apiKey, logger)
        {
        }

        /// <summary>Gets territories, optionally including address and order information.</summary>
        /// <param name="parameters">Optional filters. Null requests the unfiltered collection.</param>
        /// <param name="resultResponse">The existing SDK transport or parsing error, if any.</param>
        public TerritoriesResponse GetTerritories(TerritoriesQuery parameters, out ResultResponse resultResponse)
        {
            return GetJsonObjectFromAPI<TerritoriesResponse>((parameters ?? new TerritoriesQuery()).ToQueryParameters(),
                R4MEInfrastructureSettingsV5.Territories,
                HttpMethodType.Get,
                out resultResponse);
        }

        /// <summary>Gets territories asynchronously, optionally including address and order information.</summary>
        /// <param name="parameters">Optional filters. Null requests the unfiltered collection.</param>
        public Task<Tuple<TerritoriesResponse, ResultResponse>> GetTerritoriesAsync(TerritoriesQuery parameters)
        {
            return GetJsonObjectFromAPIAsync<TerritoriesResponse>((parameters ?? new TerritoriesQuery()).ToQueryParameters(),
                R4MEInfrastructureSettingsV5.Territories,
                HttpMethodType.Get);
        }
    }
}