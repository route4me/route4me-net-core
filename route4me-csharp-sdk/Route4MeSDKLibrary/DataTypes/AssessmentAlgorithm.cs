using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Route4MeSDKLibrary.DataTypes
{
    public sealed class AssessmentAlgorithm
    {
        [JsonProperty("algo_id")]
        public string AlgorithmId { get; set; }

        [JsonProperty("algo_name")]
        public string AlgorithmName { get; set; }

        [JsonProperty("algo_params")]
        public JObject Parameters { get; set; }

        [JsonProperty("created_at")]
        public long? CreatedAt { get; set; }

        [JsonProperty("detection_type")]
        public int? DetectionType { get; set; }
    }
}
