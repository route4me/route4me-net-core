using System.Collections.Generic;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Route4MeSDKLibrary.DataTypes
{
    /// <summary>One count returned by an Operational Assessment statistics operation.</summary>
    public sealed class OperationalAssessmentCount
    {
        /// <summary>The count, or null when the response does not supply one.</summary>
        [JsonProperty("counter")]
        public long? Counter { get; set; }

        /// <summary>The service's time label, without converting its format or timezone.</summary>
        [JsonProperty("time")]
        public string Time { get; set; }

        /// <summary>Additional fields, including any keys returned for field grouping.</summary>
        [JsonExtensionData]
        public IDictionary<string, JToken> AdditionalFields { get; set; }
    }
}