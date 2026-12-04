using System;
using System.Globalization;
using System.Runtime.Serialization;

using Route4MeSDK.QueryTypes;

namespace Route4MeSDKLibrary.QueryTypes.V5.Orders
{
    /// <summary>Filters for the order aggregation lookup.</summary>
    [DataContract]
    public sealed class OrderGroupFilters
    {
        /// <summary>Scheduled date strings in YYYY-MM-DD form, in caller-supplied order.</summary>
        [DataMember(Name = "scheduled_for_range")]
        public string[] ScheduledForRange { get; set; }

        /// <summary>Numeric order status codes. Values are sent unchanged; the service validates them.</summary>
        [DataMember(Name = "statuses")]
        public long[] Statuses { get; set; }
    }

    [DataContract]
    internal sealed class OrderGroupsRequest : GenericParameters
    {
        [DataMember(Name = "filters")]
        public OrderGroupFilters Filters { get; set; }

        internal static OrderGroupsRequest Create(OrderGroupFilters filters)
        {
            if (filters == null) throw new ArgumentNullException(nameof(filters));
            if (filters.ScheduledForRange == null || filters.Statuses == null)
                throw new ArgumentException("ScheduledForRange and Statuses must be supplied explicitly.", nameof(filters));
            var dates = (string[])filters.ScheduledForRange.Clone();
            foreach (var date in dates)
                if (!DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    throw new ArgumentException("ScheduledForRange must contain valid YYYY-MM-DD dates.", nameof(filters));
            return new OrderGroupsRequest
            {
                Filters = new OrderGroupFilters
                {
                    ScheduledForRange = dates,
                    Statuses = (long[])filters.Statuses.Clone()
                }
            };
        }
    }
}