using System.Collections.Generic;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Route4MeSDKLibrary.DataTypes
{
    public sealed class AssessmentMonitoringPage
    {
        [JsonProperty("data")]
        public AssessmentMonitoringRow[] Data { get; set; }

        [JsonProperty("recordsTotal")]
        public long? RecordsTotal { get; set; }

        [JsonProperty("recordsFiltered")]
        public long? RecordsFiltered { get; set; }

        [JsonExtensionData]
        public IDictionary<string, JToken> AdditionalProperties { get; set; }
    }

    public sealed class AssessmentMonitoringRow
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("member_id")]
        public long? MemberId { get; set; }

        [JsonProperty("account_id")]
        public string AccountId { get; set; }

        [JsonProperty("first_name")]
        public string FirstName { get; set; }

        [JsonProperty("last_name")]
        public string LastName { get; set; }

        [JsonProperty("email")]
        public string Email { get; set; }

        [JsonProperty("company_name")]
        public string CompanyName { get; set; }

        [JsonProperty("vendor")]
        public string Vendor { get; set; }

        [JsonProperty("vendor_company_name")]
        public string VendorCompanyName { get; set; }

        [JsonProperty("affiliate_company_name")]
        public string AffiliateCompanyName { get; set; }

        [JsonProperty("vehicles")]
        public long? Vehicles { get; set; }

        [JsonProperty("period_vehicles")]
        public long? PeriodVehicles { get; set; }

        [JsonProperty("routes")]
        public long? Routes { get; set; }

        [JsonProperty("period_routes")]
        public long? PeriodRoutes { get; set; }

        [JsonProperty("gps")]
        public long? Gps { get; set; }

        [JsonProperty("gps_formatted")]
        public string GpsFormatted { get; set; }

        [JsonProperty("period_gps")]
        public long? PeriodGps { get; set; }

        /// <summary>The service returns formatted text or a numeric zero for an empty period.</summary>
        [JsonProperty("period_gps_formatted")]
        public JToken PeriodGpsFormatted { get; set; }

        [JsonProperty("distance_saving")]
        public long? DistanceSaving { get; set; }

        [JsonProperty("distance_saving_formatted")]
        public string DistanceSavingFormatted { get; set; }

        [JsonProperty("period_distance_saving")]
        public decimal? PeriodDistanceSaving { get; set; }

        [JsonProperty("period_distance_saving_formatted")]
        public string PeriodDistanceSavingFormatted { get; set; }

        [JsonProperty("time_saving")]
        public long? TimeSaving { get; set; }

        [JsonProperty("period_time_saving")]
        public decimal? PeriodTimeSaving { get; set; }

        [JsonProperty("money_saving")]
        public decimal? MoneySaving { get; set; }

        [JsonProperty("period_money_saving")]
        public decimal? PeriodMoneySaving { get; set; }

        [JsonProperty("oa_report_url")]
        public string OaReportUrl { get; set; }

        [JsonProperty("oa_routes_report_url")]
        public string OaRoutesReportUrl { get; set; }

        [JsonProperty("oa_period_routes_report_url")]
        public string OaPeriodRoutesReportUrl { get; set; }

        [JsonExtensionData]
        public IDictionary<string, JToken> AdditionalProperties { get; set; }
    }
}
