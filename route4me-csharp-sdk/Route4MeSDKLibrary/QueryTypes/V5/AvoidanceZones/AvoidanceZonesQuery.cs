using System.Globalization;

using Route4MeSDK.QueryTypes;

namespace Route4MeSDKLibrary.QueryTypes.V5.AvoidanceZones
{
    /// <summary>Optional area filters for the V5 avoidance-zone collection.</summary>
    public sealed class AvoidanceZonesQuery
    {
        /// <summary>Latitude of the area center. Null omits the filter.</summary>
        public double? PositionLatitude { get; set; }

        /// <summary>Longitude of the area center. Null omits the filter.</summary>
        public double? PositionLongitude { get; set; }

        /// <summary>Area radius. Null leaves the service default in effect.</summary>
        public double? Distance { get; set; }

        internal GenericParameters ToQueryParameters()
        {
            var query = new GenericParameters();
            if (PositionLatitude.HasValue) query.ParametersCollection.Add("position_lat", PositionLatitude.Value.ToString("R", CultureInfo.InvariantCulture));
            if (PositionLongitude.HasValue) query.ParametersCollection.Add("position_lng", PositionLongitude.Value.ToString("R", CultureInfo.InvariantCulture));
            if (Distance.HasValue) query.ParametersCollection.Add("distance", Distance.Value.ToString("R", CultureInfo.InvariantCulture));
            return query;
        }
    }
}