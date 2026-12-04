using System.Globalization;

using Route4MeSDK.QueryTypes;

namespace Route4MeSDKLibrary.QueryTypes.V5.Activities
{
    /// <summary>Optional search filters and pagination for the activity feed.</summary>
    public sealed class ActivityFeedQuery
    {
        /// <summary>Search phrase in the activity message.</summary>
        public string Query { get; set; }

        /// <summary>Route ID filter.</summary>
        public string RouteId { get; set; }

        /// <summary>Activity type filter.</summary>
        public string ActivityType { get; set; }

        /// <summary>Member ID filter.</summary>
        public decimal? MemberId { get; set; }

        /// <summary>Whether to include team activities.</summary>
        public bool? Team { get; set; }

        /// <summary>Start of the activity time range.</summary>
        public decimal? Start { get; set; }

        /// <summary>End of the activity time range.</summary>
        public decimal? End { get; set; }

        /// <summary>Number of records to request.</summary>
        public decimal? Limit { get; set; }

        /// <summary>Starting record offset.</summary>
        public decimal? Offset { get; set; }

        internal static GenericParameters ToParameters(ActivityFeedQuery query)
        {
            var parameters = new GenericParameters();
            if (query == null) return parameters;

            void Add(string name, string value)
            {
                if (value != null) parameters.ParametersCollection.Add(name, value);
            }

            Add("query", query.Query);
            Add("route_id", query.RouteId);
            Add("activity_type", query.ActivityType);
            Add("member_id", query.MemberId?.ToString(CultureInfo.InvariantCulture));
            if (query.Team.HasValue) Add("team", query.Team.Value ? "true" : "false");
            Add("start", query.Start?.ToString(CultureInfo.InvariantCulture));
            Add("end", query.End?.ToString(CultureInfo.InvariantCulture));
            Add("limit", query.Limit?.ToString(CultureInfo.InvariantCulture));
            Add("offset", query.Offset?.ToString(CultureInfo.InvariantCulture));
            return parameters;
        }
    }
}