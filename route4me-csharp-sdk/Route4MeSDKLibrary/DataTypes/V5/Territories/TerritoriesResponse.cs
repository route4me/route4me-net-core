using System.Runtime.Serialization;

using Route4MeSDK.DataTypes;

namespace Route4MeSDKLibrary.DataTypes.V5.Territories
{
    /// <summary>The V5 territories collection response.</summary>
    [DataContract]
    public sealed class TerritoriesResponse
    {
        /// <summary>The territories returned by the service.</summary>
        [DataMember(Name = "results", EmitDefaultValue = false)]
        public TerritoryResult[] Results { get; set; }
    }

    /// <summary>A V5 territory with optional address and order information.</summary>
    [DataContract]
    public sealed class TerritoryResult
    {
        /// <summary>Territory identifier.</summary>
        [DataMember(Name = "territory_id", EmitDefaultValue = false)]
        public string TerritoryId { get; set; }

        /// <summary>Territory name.</summary>
        [DataMember(Name = "territory_name", EmitDefaultValue = false)]
        public string TerritoryName { get; set; }

        /// <summary>Territory color.</summary>
        [DataMember(Name = "territory_color", EmitDefaultValue = false)]
        public string TerritoryColor { get; set; }

        /// <summary>Owning member identifier, when supplied.</summary>
        [DataMember(Name = "member_id", EmitDefaultValue = false)]
        public long? MemberId { get; set; }

        /// <summary>Existing territory shape representation.</summary>
        [DataMember(Name = "territory", EmitDefaultValue = false)]
        public Territory Territory { get; set; }

        /// <summary>Address identifiers, when requested and supplied.</summary>
        [DataMember(Name = "addresses", EmitDefaultValue = false)]
        public long[] Addresses { get; set; }

        /// <summary>Address count, or null when not supplied.</summary>
        [DataMember(Name = "addresses_count", EmitDefaultValue = false)]
        public long? AddressesCount { get; set; }

        /// <summary>Order identifiers, when requested and supplied.</summary>
        [DataMember(Name = "orders", EmitDefaultValue = false)]
        public long[] Orders { get; set; }

        /// <summary>Order count, or null when not supplied.</summary>
        [DataMember(Name = "orders_count", EmitDefaultValue = false)]
        public long? OrdersCount { get; set; }
    }
}