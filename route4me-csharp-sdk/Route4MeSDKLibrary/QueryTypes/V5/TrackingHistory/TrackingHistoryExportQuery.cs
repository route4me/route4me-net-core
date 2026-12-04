using System.Globalization;

using Route4MeSDK.QueryTypes;

namespace Route4MeSDKLibrary.QueryTypes.V5.TrackingHistory
{
    /// <summary>Optional filters for a tracking-history export file.</summary>
    public sealed class TrackingHistoryExportQuery
    {
        /// <summary>Device identifier.</summary>
        public string DeviceId { get; set; }

        /// <summary>Member identifier.</summary>
        public long? MemberId { get; set; }

        /// <summary>Output format: csv, json or xml.</summary>
        public string Format { get; set; }

        /// <summary>Use custom to select an explicit start/end time range.</summary>
        public string TimePeriod { get; set; }

        /// <summary>Whether to retrieve only the last device position.</summary>
        public bool? LastPosition { get; set; }

        /// <summary>Start of the range, in Unix seconds.</summary>
        public long? StartDate { get; set; }

        /// <summary>End of the range, in Unix seconds.</summary>
        public long? EndDate { get; set; }

        /// <summary>The optional show_cd service filter.</summary>
        public bool? ShowCd { get; set; }

        /// <summary>The optional show_mmd service filter.</summary>
        public bool? ShowMmd { get; set; }

        /// <summary>Route identifier.</summary>
        public string RouteId { get; set; }

        /// <summary>Whether to request the file download response.</summary>
        public bool? Download { get; set; }

        /// <summary>Time-zone filter.</summary>
        public string TimeZone { get; set; }

        internal GenericParameters ToQueryParameters()
        {
            var query = new GenericParameters();
            if (DeviceId != null) query.ParametersCollection.Add("device_id", DeviceId);
            if (MemberId.HasValue) query.ParametersCollection.Add("member_id", MemberId.Value.ToString(CultureInfo.InvariantCulture));
            if (Format != null) query.ParametersCollection.Add("format", Format);
            if (TimePeriod != null) query.ParametersCollection.Add("time_period", TimePeriod);
            if (LastPosition.HasValue) query.ParametersCollection.Add("last_position", LastPosition.Value ? "true" : "false");
            if (StartDate.HasValue) query.ParametersCollection.Add("start_date", StartDate.Value.ToString(CultureInfo.InvariantCulture));
            if (EndDate.HasValue) query.ParametersCollection.Add("end_date", EndDate.Value.ToString(CultureInfo.InvariantCulture));
            if (ShowCd.HasValue) query.ParametersCollection.Add("show_cd", ShowCd.Value ? "true" : "false");
            if (ShowMmd.HasValue) query.ParametersCollection.Add("show_mmd", ShowMmd.Value ? "true" : "false");
            if (RouteId != null) query.ParametersCollection.Add("route_id", RouteId);
            if (Download.HasValue) query.ParametersCollection.Add("download", Download.Value ? "true" : "false");
            if (TimeZone != null) query.ParametersCollection.Add("tz", TimeZone);
            return query;
        }
    }
}