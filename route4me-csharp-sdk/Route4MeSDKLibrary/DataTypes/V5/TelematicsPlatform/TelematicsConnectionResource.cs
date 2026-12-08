using System.Collections.Generic;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Route4MeSDK.DataTypes.V5.TelematicsPlatform
{
    /// <summary>A connection returned by the V5 telematics proxy. Some response properties can contain credentials.</summary>
    public sealed class TelematicsConnectionResource
    {
        /// <summary>Connection identifier.</summary>
        [JsonProperty("id")]
        public long? Id { get; set; }

        /// <summary>User identifier.</summary>
        [JsonProperty("user_id")]
        public long? UserId { get; set; }

        /// <summary>Root member identifier.</summary>
        [JsonProperty("root_member_id")]
        public long? RootMemberId { get; set; }

        /// <summary>Connection name.</summary>
        [JsonProperty("name")]
        public string Name { get; set; }

        /// <summary>Vendor name.</summary>
        [JsonProperty("vendor")]
        public string Vendor { get; set; }

        /// <summary>Vendor host.</summary>
        [JsonProperty("host")]
        public string Host { get; set; }

        /// <summary>API key returned for the connection, when present. Treat this value as sensitive.</summary>
        [JsonProperty("api_key")]
        public string ApiKey { get; set; }

        /// <summary>Vendor account identifier.</summary>
        [JsonProperty("account_id")]
        public string AccountId { get; set; }

        /// <summary>Username returned for the connection, when present.</summary>
        [JsonProperty("username")]
        public string Username { get; set; }

        /// <summary>Password returned for the connection, when present. Treat this value as sensitive.</summary>
        [JsonProperty("password")]
        public string Password { get; set; }

        /// <summary>Connection token returned by the service. Treat this value as sensitive.</summary>
        [JsonProperty("connection_token")]
        public string ConnectionToken { get; set; }

        /// <summary>Vendor identifier.</summary>
        [JsonProperty("vendor_id")]
        public long? VendorId { get; set; }

        /// <summary>Whether the connection is enabled.</summary>
        [JsonProperty("is_enabled")]
        public bool? IsEnabled { get; set; }

        /// <summary>Configured vehicle position refresh rate.</summary>
        [JsonProperty("vehicle_position_refresh_rate")]
        public long? VehiclePositionRefreshRate { get; set; }

        /// <summary>Configured maximum idle time.</summary>
        [JsonProperty("max_idle_time")]
        public long? MaxIdleTime { get; set; }

        /// <summary>Count of synchronized vehicles.</summary>
        [JsonProperty("synced_vehicles_count")]
        public long? SyncedVehiclesCount { get; set; }

        /// <summary>Count of synchronized addresses.</summary>
        [JsonProperty("synced_addresses_count")]
        public long? SyncedAddressesCount { get; set; }

        /// <summary>Total vehicle count.</summary>
        [JsonProperty("total_vehicles_count")]
        public long? TotalVehiclesCount { get; set; }

        /// <summary>Total address count.</summary>
        [JsonProperty("total_addresses_count")]
        public long? TotalAddressesCount { get; set; }

        /// <summary>Vehicle reload timestamp as returned.</summary>
        [JsonProperty("last_vehicles_reload")]
        public string LastVehiclesReload { get; set; }

        /// <summary>Address reload timestamp as returned.</summary>
        [JsonProperty("last_addresses_reload")]
        public string LastAddressesReload { get; set; }

        /// <summary>Position reload timestamp as returned.</summary>
        [JsonProperty("last_position_reload")]
        public string LastPositionReload { get; set; }

        /// <summary>Whether vehicle synchronization is enabled.</summary>
        [JsonProperty("enable_vehicles_sync")]
        public bool? EnableVehiclesSync { get; set; }

        /// <summary>Whether address synchronization is enabled.</summary>
        [JsonProperty("enable_addresses_sync")]
        public bool? EnableAddressesSync { get; set; }

        /// <summary>Connection status returned by the service.</summary>
        [JsonProperty("connection_status")]
        public bool? ConnectionStatus { get; set; }

        /// <summary>Connection status message.</summary>
        [JsonProperty("connection_message")]
        public string ConnectionMessage { get; set; }

        /// <summary>Vendor-specific connection metadata.</summary>
        [JsonProperty("metadata")]
        public JObject Metadata { get; set; }

        /// <summary>Synchronization entities in their reported order, including any vendor-specific fields.</summary>
        [JsonProperty("sync_entities")]
        public JObject[] SyncEntities { get; set; }

        /// <summary>Creation timestamp as returned.</summary>
        [JsonProperty("created_at")]
        public string CreatedAt { get; set; }

        /// <summary>Update timestamp as returned.</summary>
        [JsonProperty("updated_at")]
        public string UpdatedAt { get; set; }

        /// <summary>Additional connection fields returned by the service.</summary>
        [JsonExtensionData]
        public IDictionary<string, JToken> AdditionalProperties { get; set; }
    }
}
