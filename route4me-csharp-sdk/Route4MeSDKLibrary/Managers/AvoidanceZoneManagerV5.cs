using System;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.AvoidanceZones;
using Route4MeSDKLibrary.QueryTypes.V5.AvoidanceZones;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads V5 avoidance zones using bearer authentication.</summary>
    public class AvoidanceZoneManagerV5 : Route4MeManagerBase
    {
        public AvoidanceZoneManagerV5(string apiKey) : base(apiKey)
        {
        }

        public AvoidanceZoneManagerV5(string apiKey, ILogger logger) : base(apiKey, logger)
        {
        }

        /// <summary>Gets avoidance zones, optionally filtered by area.</summary>
        /// <param name="parameters">Optional filters. Null omits all query filters.</param>
        /// <param name="resultResponse">The existing SDK transport or parsing error, if any.</param>
        public AvoidanceZonesResponse GetAvoidanceZones(AvoidanceZonesQuery parameters, out ResultResponse resultResponse)
        {
            return GetJsonObjectFromAPI<AvoidanceZonesResponse>((parameters ?? new AvoidanceZonesQuery()).ToQueryParameters(),
                R4MEInfrastructureSettingsV5.AvoidanceZones, HttpMethodType.Get, out resultResponse);
        }

        /// <summary>Gets avoidance zones asynchronously, optionally filtered by area.</summary>
        /// <param name="parameters">Optional filters. Null omits all query filters.</param>
        public Task<Tuple<AvoidanceZonesResponse, ResultResponse>> GetAvoidanceZonesAsync(AvoidanceZonesQuery parameters)
        {
            return GetJsonObjectFromAPIAsync<AvoidanceZonesResponse>((parameters ?? new AvoidanceZonesQuery()).ToQueryParameters(),
                R4MEInfrastructureSettingsV5.AvoidanceZones, HttpMethodType.Get);
        }
    }
}