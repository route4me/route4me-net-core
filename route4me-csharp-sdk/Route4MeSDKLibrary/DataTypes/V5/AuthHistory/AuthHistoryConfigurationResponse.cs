using System.Runtime.Serialization;

namespace Route4MeSDKLibrary.DataTypes.V5.AuthHistory
{
    /// <summary>API capabilities and preferences for authentication-history queries.</summary>
    [DataContract]
    public sealed class AuthHistoryConfigurationResponse
    {
        /// <summary>Supported query capabilities. Null means no capabilities object was supplied.</summary>
        [DataMember(Name = "api_capabilities", EmitDefaultValue = false)]
        public AuthHistoryCapabilities ApiCapabilities { get; set; }

        /// <summary>Query preferences. Null means no preferences object was supplied.</summary>
        [DataMember(Name = "api_preferences", EmitDefaultValue = false)]
        public AuthHistoryPreferences ApiPreferences { get; set; }
    }

    /// <summary>Authentication-history field and search capabilities.</summary>
    [DataContract]
    public sealed class AuthHistoryCapabilities
    {
        /// <summary>Supported sortable field names; null and an empty array remain distinct.</summary>
        [DataMember(Name = "sortable_fields", EmitDefaultValue = false)]
        public string[] SortableFields { get; set; }

        /// <summary>Supported filterable field names; null and an empty array remain distinct.</summary>
        [DataMember(Name = "filterable_fields", EmitDefaultValue = false)]
        public string[] FilterableFields { get; set; }

        /// <summary>Whether search is supported. Null means the value was not supplied or was null.</summary>
        [DataMember(Name = "search", EmitDefaultValue = false)]
        public bool? Search { get; set; }
    }

    /// <summary>Authentication-history search and pagination preferences.</summary>
    [DataContract]
    public sealed class AuthHistoryPreferences
    {
        /// <summary>Whether server-side search is required; null retains an unspecified value.</summary>
        [DataMember(Name = "force_server_side_search", EmitDefaultValue = false)]
        public bool? ForceServerSideSearch { get; set; }

        /// <summary>Whether partial loading is preferred; null retains an unspecified value.</summary>
        [DataMember(Name = "partial_load", EmitDefaultValue = false)]
        public bool? PartialLoad { get; set; }

        /// <summary>Whether simple pagination is preferred; null retains an unspecified value.</summary>
        [DataMember(Name = "simple_pagination", EmitDefaultValue = false)]
        public bool? SimplePagination { get; set; }
    }
}