using Newtonsoft.Json;

namespace Route4MeSDKLibrary.DataTypes
{
    /// <summary>The response from an affiliate list or active-affiliate list read.</summary>
    public sealed class OperationalAssessmentAffiliateList
    {
        /// <summary>The returned affiliates; null when the data member is missing or null.</summary>
        [JsonProperty("data")]
        public OperationalAssessmentAffiliate[] Data { get; set; }
    }

    /// <summary>The response from an individual affiliate read.</summary>
    public sealed class OperationalAssessmentAffiliateResponse
    {
        /// <summary>The returned affiliate; null when the data member is missing or null.</summary>
        [JsonProperty("data")]
        public OperationalAssessmentAffiliate Data { get; set; }
    }

    /// <summary>Affiliate information described by the Operational Assessment User_admin schema.</summary>
    public sealed class OperationalAssessmentAffiliate
    {
        /// <summary>The affiliate's user ID.</summary>
        [JsonProperty("user_id")]
        public string UserId { get; set; }

        /// <summary>The company name.</summary>
        [JsonProperty("company_name")]
        public string CompanyName { get; set; }

        /// <summary>The phone number as text.</summary>
        [JsonProperty("phone_number")]
        public string PhoneNumber { get; set; }

        /// <summary>The locale code supplied by the service.</summary>
        [JsonProperty("locale")]
        public string Locale { get; set; }

        /// <summary>The first name.</summary>
        [JsonProperty("first_name")]
        public string FirstName { get; set; }

        /// <summary>The last name.</summary>
        [JsonProperty("last_name")]
        public string LastName { get; set; }

        /// <summary>The service's measurement value; null when omitted or null.</summary>
        [JsonProperty("measurement")]
        public long? Measurement { get; set; }

        /// <summary>The timezone supplied by the service.</summary>
        [JsonProperty("timezone")]
        public string Timezone { get; set; }

        /// <summary>The website as text.</summary>
        [JsonProperty("website")]
        public string Website { get; set; }

        /// <summary>The email value supplied by the service.</summary>
        [JsonProperty("email")]
        public string Email { get; set; }
    }
}