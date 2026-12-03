using System.Collections.Generic;
using System.Runtime.Serialization;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Route4MeSDK.DataTypes
{
    /// <summary>
    ///     One Route4Me OA activity event and the accompanying feed metadata.
    /// </summary>
    [DataContract]
    public sealed class ActivityFeedEventResponse
    {
        /// <summary>
        ///     The requested activity event.
        /// </summary>
        [DataMember(Name = "data", EmitDefaultValue = false)]
        public ActivityFeedEvent Data { get; set; }

        /// <summary>
        ///     Metadata returned with the event.
        /// </summary>
        [DataMember(Name = "metadata", EmitDefaultValue = false)]
        public ActivityFeedEventMetadata Metadata { get; set; }

        /// <summary>
        ///     Additional response fields supplied by the API.
        /// </summary>
        [JsonExtensionData]
        public IDictionary<string, JToken> AdditionalFields { get; set; } = new Dictionary<string, JToken>();
    }

    /// <summary>
    ///     Activity-event fields returned by the Route4Me OA event endpoint.
    /// </summary>
    [DataContract]
    public sealed class ActivityFeedEvent
    {
        /// <summary>
        ///     Unique event ID.
        /// </summary>
        [DataMember(Name = "event_id", EmitDefaultValue = false)]
        public string EventId { get; set; }

        /// <summary>
        ///     Activity feed entry ID.
        /// </summary>
        [DataMember(Name = "activity_feed_id", EmitDefaultValue = false)]
        public string ActivityFeedId { get; set; }

        /// <summary>
        ///     Activity type, such as route.created.
        /// </summary>
        [DataMember(Name = "activity_type", EmitDefaultValue = false)]
        public string ActivityType { get; set; }

        /// <summary>
        ///     Human-readable activity message.
        /// </summary>
        [DataMember(Name = "activity_message", EmitDefaultValue = false)]
        public string ActivityMessage { get; set; }

        /// <summary>
        ///     Unix timestamp when the activity occurred.
        /// </summary>
        [DataMember(Name = "activity_timestamp", EmitDefaultValue = false)]
        public long? ActivityTimestamp { get; set; }

        /// <summary>
        ///     Whether the event is hidden in the feed.
        /// </summary>
        [DataMember(Name = "hidden", EmitDefaultValue = false)]
        public bool? Hidden { get; set; }

        /// <summary>
        ///     Route associated with the event, when present.
        /// </summary>
        [DataMember(Name = "route_id", EmitDefaultValue = false)]
        public string RouteId { get; set; }

        /// <summary>
        ///     Additional event fields supplied by the API.
        /// </summary>
        [JsonExtensionData]
        public IDictionary<string, JToken> AdditionalFields { get; set; } = new Dictionary<string, JToken>();
    }

    /// <summary>
    ///     Metadata accompanying a Route4Me OA activity event.
    /// </summary>
    [DataContract]
    public sealed class ActivityFeedEventMetadata
    {
        /// <summary>
        ///     Response language, when supplied.
        /// </summary>
        [DataMember(Name = "current_lang", EmitDefaultValue = false)]
        public string CurrentLanguage { get; set; }

        /// <summary>
        ///     Activity types available in the feed.
        /// </summary>
        [DataMember(Name = "type_list", EmitDefaultValue = false)]
        public string[] TypeList { get; set; }

        /// <summary>
        ///     Additional metadata fields supplied by the API.
        /// </summary>
        [JsonExtensionData]
        public IDictionary<string, JToken> AdditionalFields { get; set; } = new Dictionary<string, JToken>();
    }
}