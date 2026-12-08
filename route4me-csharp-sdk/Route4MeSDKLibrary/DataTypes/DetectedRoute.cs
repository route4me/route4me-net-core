using System.Collections.Generic;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Route4MeSDKLibrary.DataTypes
{
    /// <summary>The response to a detected-route list or detail request.</summary>
    public sealed class DetectedRouteResponse
    {
        [JsonProperty("data")]
        public DetectedRoute[] Data { get; set; }

        [JsonExtensionData]
        public IDictionary<string, JToken> AdditionalProperties { get; set; }
    }

    public sealed class DetectedRoute
    {
        [JsonProperty("internal_route_id")]
        public string InternalRouteId { get; set; }

        [JsonProperty("detected_route_id")]
        public string DetectedRouteId { get; set; }

        [JsonProperty("matched_route_id")]
        public string MatchedRouteId { get; set; }

        [JsonProperty("route_name")]
        public string RouteName { get; set; }

        [JsonProperty("created_timestamp")]
        public long? CreatedTimestamp { get; set; }

        [JsonProperty("match_timestamp")]
        public string MatchTimestamp { get; set; }

        [JsonProperty("route_time")]
        public long? RouteTime { get; set; }

        [JsonProperty("route_duration")]
        public long? RouteDuration { get; set; }

        [JsonProperty("detected_route_start")]
        public long? DetectedRouteStart { get; set; }

        [JsonProperty("detected_route_duration")]
        public long? DetectedRouteDuration { get; set; }

        [JsonProperty("trip_distance")]
        public double? TripDistance { get; set; }

        [JsonProperty("stops_count")]
        public long? StopsCount { get; set; }

        [JsonProperty("stops_detection_confidence")]
        public double? StopsDetectionConfidence { get; set; }

        [JsonProperty("is_round_trip")]
        public bool? IsRoundTrip { get; set; }

        [JsonProperty("is_eligible")]
        public bool? IsEligible { get; set; }

        [JsonProperty("vehicle_id")]
        public string VehicleId { get; set; }

        [JsonProperty("vehicle_alias")]
        public string VehicleAlias { get; set; }

        [JsonProperty("vehicle_make")]
        public string VehicleMake { get; set; }

        [JsonProperty("vehicle_model")]
        public string VehicleModel { get; set; }

        [JsonProperty("vehicle_license_plate")]
        public string VehicleLicensePlate { get; set; }

        [JsonExtensionData]
        public IDictionary<string, JToken> AdditionalProperties { get; set; }
    }
}
