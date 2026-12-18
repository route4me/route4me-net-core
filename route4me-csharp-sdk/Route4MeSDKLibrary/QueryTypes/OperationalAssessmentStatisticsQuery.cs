namespace Route4MeSDKLibrary.QueryTypes
{
    /// <summary>Time range and optional filters for Operational Assessment counts.</summary>
    public sealed class OperationalAssessmentStatisticsQuery
    {
        public OperationalAssessmentStatisticsQuery(long fromTimestamp, long trimTimestamp)
        {
            FromTimestamp = fromTimestamp;
            TrimTimestamp = trimTimestamp;
        }

        /// <summary>Start of the requested period, as a Unix timestamp.</summary>
        public long FromTimestamp { get; }

        /// <summary>End of the requested period, as a Unix timestamp.</summary>
        public long TrimTimestamp { get; }

        /// <summary>Optional grouping period. Null leaves the service default unchanged.</summary>
        public string GroupPeriod { get; set; }

        /// <summary>Optional filter name, such as member_id.</summary>
        public string FilterName { get; set; }

        /// <summary>Optional filter value.</summary>
        public string FilterValue { get; set; }
    }
}