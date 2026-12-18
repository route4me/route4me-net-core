using Newtonsoft.Json;

namespace Route4MeSDKLibrary.DataTypes
{
    /// <summary>A page of API keys and its server-reported pagination metadata.</summary>
    public sealed class OperationalAssessmentApiKeyList
    {
        [JsonProperty("data", Required = Required.Always)]
        public OperationalAssessmentApiKey[] Data { get; set; }

        [JsonProperty("metadata")]
        public OperationalAssessmentApiKeyPage Metadata { get; set; }
    }

    public sealed class OperationalAssessmentApiKeyPage
    {
        [JsonProperty("offset")]
        public long? Offset { get; set; }

        [JsonProperty("limit")]
        public long? Limit { get; set; }
    }

    public sealed class OperationalAssessmentApiKey
    {
        [JsonProperty("api_key_id")]
        public string ApiKeyId { get; set; }

        [JsonProperty("owner_id")]
        public string OwnerId { get; set; }

        [JsonProperty("creator_id")]
        public string CreatorId { get; set; }

        [JsonProperty("public")]
        public string PublicKey { get; set; }

        [JsonProperty("private")]
        public string PrivateKey { get; set; }

        [JsonProperty("is_active")]
        public bool? IsActive { get; set; }

        [JsonProperty("ttl")]
        public long? Ttl { get; set; }

        [JsonProperty("created_at")]
        public long? CreatedAt { get; set; }
    }
}
