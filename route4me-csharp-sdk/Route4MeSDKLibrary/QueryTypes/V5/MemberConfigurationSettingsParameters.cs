namespace Route4MeSDK.QueryTypes.V5
{
    /// <summary>Optional query filters for the V5 member configuration settings GET.</summary>
    public sealed class MemberConfigurationSettingsParameters : GenericParameters
    {
        /// <summary>The optional mcs selector, passed unchanged; null omits it.</summary>
        [HttpQueryMember(Name = "mcs", EmitDefaultValue = false)]
        public string Mcs { get; set; }

        /// <summary>The optional configuration key filter, passed unchanged; null omits it.</summary>
        [HttpQueryMember(Name = "config_key", EmitDefaultValue = false)]
        public string ConfigKey { get; set; }
    }
}