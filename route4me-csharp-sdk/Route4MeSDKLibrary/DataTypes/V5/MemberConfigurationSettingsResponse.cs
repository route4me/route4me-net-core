using System.Runtime.Serialization;

namespace Route4MeSDK.DataTypes.V5
{
    /// <summary>The IndexResponse envelope from the member configuration settings GET.</summary>
    [DataContract]
    public sealed class MemberConfigurationSettingsResponse
    {
        /// <summary>The service's result string; absent values are not replaced with OK.</summary>
        [DataMember(Name = "result", EmitDefaultValue = false)]
        public string Result { get; set; }

        /// <summary>The returned settings, or null when data was absent or null.</summary>
        [DataMember(Name = "data", EmitDefaultValue = false)]
        public MemberConfigurationSetting[] Data { get; set; }
    }

    /// <summary>A returned setting. Configuration keys and values can contain sensitive information.</summary>
    [DataContract]
    public sealed class MemberConfigurationSetting
    {
        /// <summary>The member identifier, or null when absent.</summary>
        [DataMember(Name = "member_id", EmitDefaultValue = false)]
        public long? MemberId { get; set; }

        /// <summary>The configuration key. Avoid including it in diagnostic output.</summary>
        [DataMember(Name = "config_key", EmitDefaultValue = false)]
        public string ConfigKey { get; set; }

        /// <summary>The returned configuration value. Avoid including it in diagnostic output.</summary>
        [DataMember(Name = "config_value", EmitDefaultValue = false)]
        public string ConfigValue { get; set; }

        /// <summary>Whether the service marks the value hidden, or null when absent.</summary>
        [DataMember(Name = "is_hidden_value", EmitDefaultValue = false)]
        public bool? IsHiddenValue { get; set; }

        /// <summary>Whether the service permits unhiding the value, or null when absent.</summary>
        [DataMember(Name = "can_unhide_value", EmitDefaultValue = false)]
        public bool? CanUnhideValue { get; set; }
    }
}