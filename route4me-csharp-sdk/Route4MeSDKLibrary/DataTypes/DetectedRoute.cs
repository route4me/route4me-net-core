using System.Collections.Generic;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Route4MeSDKLibrary.DataTypes
{
    /// <summary>The response to a detected-route list or detail request.</summary>
    public sealed class DetectedRouteResponse
    {
        /// <summary>Detected-route rows, or null when the service omits the array or returns null.</summary>
        [JsonProperty("data")]
        public DetectedRoute[] Data { get; set; }

        /// <summary>Additional response members not mapped to a named property.</summary>
        [JsonExtensionData]
        public IDictionary<string, JToken> AdditionalProperties { get; set; }
    }

    /// <summary>A detected route and its related vehicle information from Operational Assessment.</summary>
    /// <remarks>Optional values remain null when absent. Time and distance values are not converted to other units.</remarks>
    public sealed class DetectedRoute
    {
        /// <summary>The internal route ID used for a detected-route detail request.</summary>
        [JsonProperty("internal_route_id")]
        public string InternalRouteId { get; set; }

        /// <summary>The detected route's identifier.</summary>
        [JsonProperty("detected_route_id")]
        public string DetectedRouteId { get; set; }

        /// <summary>The identifier of the matched route.</summary>
        [JsonProperty("matched_route_id")]
        public string MatchedRouteId { get; set; }

        /// <summary>The route name supplied by the service.</summary>
        [JsonProperty("route_name")]
        public string RouteName { get; set; }

        /// <summary>The route creation timestamp supplied by the service.</summary>
        [JsonProperty("created_timestamp")]
        public long? CreatedTimestamp { get; set; }

        /// <summary>The match timestamp represented as text by the service.</summary>
        [JsonProperty("match_timestamp")]
        public string MatchTimestamp { get; set; }

        /// <summary>The route time value supplied by the service.</summary>
        [JsonProperty("route_time")]
        public long? RouteTime { get; set; }

        /// <summary>The route duration supplied by the service.</summary>
        [JsonProperty("route_duration")]
        public long? RouteDuration { get; set; }

        /// <summary>The detected route start value supplied by the service.</summary>
        [JsonProperty("detected_route_start")]
        public long? DetectedRouteStart { get; set; }

        /// <summary>The detected route duration supplied by the service.</summary>
        [JsonProperty("detected_route_duration")]
        public long? DetectedRouteDuration { get; set; }

        /// <summary>The trip distance supplied by the service.</summary>
        [JsonProperty("trip_distance")]
        public double? TripDistance { get; set; }

        /// <summary>The number of stops reported for the route.</summary>
        [JsonProperty("stops_count")]
        public long? StopsCount { get; set; }

        /// <summary>The stop detection confidence value supplied by the service.</summary>
        [JsonProperty("stops_detection_confidence")]
        public double? StopsDetectionConfidence { get; set; }

        /// <summary>Whether the service identifies the route as a round trip.</summary>
        [JsonProperty("is_round_trip")]
        public bool? IsRoundTrip { get; set; }

        /// <summary>Whether the service marks the route as eligible.</summary>
        [JsonProperty("is_eligible")]
        public bool? IsEligible { get; set; }

        /// <summary>The related vehicle's identifier.</summary>
        [JsonProperty("vehicle_id")]
        public string VehicleId { get; set; }

        /// <summary>The related vehicle's alias.</summary>
        [JsonProperty("vehicle_alias")]
        public string VehicleAlias { get; set; }

        /// <summary>The related vehicle's make.</summary>
        [JsonProperty("vehicle_make")]
        public string VehicleMake { get; set; }

        /// <summary>The related vehicle's model.</summary>
        [JsonProperty("vehicle_model")]
        public string VehicleModel { get; set; }

        /// <summary>The related vehicle's license plate.</summary>
        [JsonProperty("vehicle_license_plate")]
        public string VehicleLicensePlate { get; set; }

        /// <summary>Additional route members not mapped to a named property.</summary>
        [JsonExtensionData]
        public IDictionary<string, JToken> AdditionalProperties { get; set; }
    }
}
