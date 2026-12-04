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
        /// <exception cref="ArgumentOutOfRangeException">A supplied filter is NaN or infinity; ParamName identifies its property.</exception>
        public AvoidanceZonesResponse GetAvoidanceZones(AvoidanceZonesQuery parameters, out ResultResponse resultResponse)
        {
            ValidateFilters(parameters);
            return GetJsonObjectFromAPI<AvoidanceZonesResponse>((parameters ?? new AvoidanceZonesQuery()).ToQueryParameters(),
                R4MEInfrastructureSettingsV5.AvoidanceZones, HttpMethodType.Get, out resultResponse);
        }

        /// <summary>Gets avoidance zones asynchronously, optionally filtered by area.</summary>
        /// <param name="parameters">Optional filters. Null omits all query filters.</param>
        /// <exception cref="ArgumentOutOfRangeException">A supplied filter is NaN or infinity; ParamName identifies its property.</exception>
        public Task<Tuple<AvoidanceZonesResponse, ResultResponse>> GetAvoidanceZonesAsync(AvoidanceZonesQuery parameters)
        {
            ValidateFilters(parameters);
            return GetJsonObjectFromAPIAsync<AvoidanceZonesResponse>((parameters ?? new AvoidanceZonesQuery()).ToQueryParameters(),
                R4MEInfrastructureSettingsV5.AvoidanceZones, HttpMethodType.Get);
        }

        private static void ValidateFilters(AvoidanceZonesQuery parameters)
        {
            ValidateFinite(parameters?.PositionLatitude, nameof(AvoidanceZonesQuery.PositionLatitude));
            ValidateFinite(parameters?.PositionLongitude, nameof(AvoidanceZonesQuery.PositionLongitude));
            ValidateFinite(parameters?.Distance, nameof(AvoidanceZonesQuery.Distance));
        }

        private static void ValidateFinite(double? value, string propertyName)
        {
            if (value.HasValue && (double.IsNaN(value.Value) || double.IsInfinity(value.Value)))
                throw new ArgumentOutOfRangeException(propertyName, "The filter must be a finite number.");
        }
    }
}