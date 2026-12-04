using System.Runtime.Serialization;

using Route4MeSDK.DataTypes;

namespace Route4MeSDKLibrary.DataTypes.V5.AvoidanceZones
{
    /// <summary>The V5 avoidance-zone collection envelope.</summary>
    [DataContract]
    public sealed class AvoidanceZonesResponse
    {
        /// <summary>Returned zones. Null means the collection was not supplied.</summary>
        [DataMember(Name = "results", EmitDefaultValue = false)]
        public AvoidanceZoneItem[] Results { get; set; }
    }

    /// <summary>A V5 avoidance zone, with the integer member ID retained as a nullable Int64.</summary>
    [DataContract]
    public sealed class AvoidanceZoneItem
    {
        /// <summary>Territory identifier as supplied by the service.</summary>
        [DataMember(Name = "territory_id", EmitDefaultValue = false)]
        public string TerritoryId { get; set; }

        /// <summary>Territory display name.</summary>
        [DataMember(Name = "territory_name", EmitDefaultValue = false)]
        public string TerritoryName { get; set; }

        /// <summary>Territory color text as supplied by the service.</summary>
        [DataMember(Name = "territory_color", EmitDefaultValue = false)]
        public string TerritoryColor { get; set; }

        /// <summary>Integer member identifier; null retains an omitted or null value, distinct from zero.</summary>
        [DataMember(Name = "member_id", EmitDefaultValue = false)]
        public long? MemberId { get; set; }

        /// <summary>Existing string-based geometry, including its original coordinate text.</summary>
        [DataMember(Name = "territory", EmitDefaultValue = false)]
        public Territory Territory { get; set; }
    }
}