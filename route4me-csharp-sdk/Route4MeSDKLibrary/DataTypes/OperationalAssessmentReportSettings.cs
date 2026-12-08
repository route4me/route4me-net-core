using Newtonsoft.Json;

namespace Route4MeSDKLibrary.DataTypes
{
    /// <summary>The flat response from the Operational Assessment report-settings read.</summary>
    public sealed class OperationalAssessmentReportSettings
    {
        /// <summary>The service timestamp, without converting its units or timezone.</summary>
        [JsonProperty("created_at")]
        public long? CreatedAt { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("report_settings")]
        public OperationalAssessmentReportSettingsReference ReportSettings { get; set; }

        [JsonProperty("settings")]
        public OperationalAssessmentReportSettingsValues Settings { get; set; }

        [JsonProperty("settings_id")]
        public string SettingsId { get; set; }

        /// <summary>The service timestamp, without converting its units or timezone.</summary>
        [JsonProperty("updated_at")]
        public long? UpdatedAt { get; set; }

        [JsonProperty("user_id")]
        public string UserId { get; set; }
    }

    /// <summary>The nested report_settings reference; distinct from the outer settings_id.</summary>
    public sealed class OperationalAssessmentReportSettingsReference
    {
        [JsonProperty("ID")]
        public string Id { get; set; }
    }

    /// <summary>Optional settings values. A missing or null value remains null, distinct from zero.</summary>
    public sealed class OperationalAssessmentReportSettingsValues
    {
        [JsonProperty("cost_per_accident")]
        public long? CostPerAccident { get; set; }

        [JsonProperty("accidents_per_million_miles")]
        public decimal? AccidentsPerMillionMiles { get; set; }

        [JsonProperty("resource_base_pay")]
        public long? ResourceBasePay { get; set; }

        [JsonProperty("service_time_per_hour")]
        public long? ServiceTimePerHour { get; set; }

        [JsonProperty("miles_per_gallon")]
        public long? MilesPerGallon { get; set; }

        [JsonProperty("drive_time_per_hour")]
        public long? DriveTimePerHour { get; set; }

        [JsonProperty("metric_tons_of_co2_per_mile")]
        public decimal? MetricTonsOfCo2PerMile { get; set; }

        [JsonProperty("member_id")]
        public long? MemberId { get; set; }

        [JsonProperty("stop_cost")]
        public long? StopCost { get; set; }

        [JsonProperty("operating_cost_mile")]
        public decimal? OperatingCostMile { get; set; }

        [JsonProperty("gallon_fuel_cost")]
        public decimal? GallonFuelCost { get; set; }
    }
}