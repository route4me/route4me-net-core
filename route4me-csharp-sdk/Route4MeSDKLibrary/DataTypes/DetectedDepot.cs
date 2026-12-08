using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Route4MeSDKLibrary.DataTypes
{
    /// <summary>Depot detected from a vehicle's GPS history.</summary>
    public sealed class DetectedDepot
    {
        [JsonProperty("detected_depot_id")]
        public string DetectedDepotId { get; set; }

        [JsonProperty("depot")]
        public double[] Coordinates { get; set; }

        [JsonProperty("polygon")]
        public double[][] Polygon { get; set; }

        [JsonProperty("polygon_hash")]
        public string PolygonHash { get; set; }

        [JsonProperty("algo_id")]
        public string AlgorithmId { get; set; }

        [JsonProperty("user_id")]
        public string UserId { get; set; }

        [JsonProperty("source_route_id")]
        public string SourceRouteId { get; set; }

        [JsonProperty("source_address_stop_type")]
        public string SourceAddressStopType { get; set; }

        [JsonProperty("source_created_timestamp")]
        public string SourceCreatedTimestamp { get; set; }

        [JsonProperty("source_type")]
        public int? SourceType { get; set; }

        [JsonProperty("probability")]
        public double? Probability { get; set; }

        [JsonProperty("metadata")]
        public DetectedDepotMetadata Metadata { get; set; }
    }

    public sealed class DetectedDepotMetadata
    {
        [JsonProperty("algo_id")]
        public string AlgorithmId { get; set; }

        [JsonProperty("algo_name")]
        public string AlgorithmName { get; set; }

        [JsonProperty("algo_params")]
        public JObject AlgorithmParameters { get; set; }
    }

    public sealed class DetectedDepotResponse
    {
        [JsonProperty("data", Required = Required.Always)]
        public DetectedDepot Data { get; set; }

        [JsonProperty("metadata")]
        public DetectedDepotMetadata Metadata { get; set; }
    }

    internal sealed class DetectedDepotListResponse
    {
        [JsonProperty("data", Required = Required.Always)]
        public DetectedDepot[] Data { get; set; }
    }
}
