using System.Globalization;

using Route4MeSDK.QueryTypes;

namespace Route4MeSDKLibrary.QueryTypes.V5.Territories
{
    /// <summary>Optional filters for the V5 territories collection.</summary>
    public sealed class TerritoriesQuery
    {
        /// <summary>Latitude of a point inside the requested territories.</summary>
        public double? Latitude { get; set; }

        /// <summary>Longitude of a point inside the requested territories.</summary>
        public double? Longitude { get; set; }

        /// <summary>Date used to filter addresses and orders.</summary>
        public string Date { get; set; }

        /// <summary>Whether to include address IDs. Null omits the filter.</summary>
        public bool? Addresses { get; set; }

        /// <summary>Whether to include order IDs. Null omits the filter.</summary>
        public bool? Orders { get; set; }

        /// <summary>Scheduled start date used to filter orders.</summary>
        public string ScheduledStart { get; set; }

        /// <summary>Scheduled end date used to filter orders.</summary>
        public string ScheduledEnd { get; set; }

        /// <summary>Whether to include address counts. Null omits the filter.</summary>
        public bool? AddressesCount { get; set; }

        /// <summary>Whether to include order counts. Null omits the filter.</summary>
        public bool? OrdersCount { get; set; }

        internal GenericParameters ToQueryParameters()
        {
            var query = new GenericParameters();
            if (Latitude.HasValue) query.ParametersCollection.Add("lat", Latitude.Value.ToString("R", CultureInfo.InvariantCulture));
            if (Longitude.HasValue) query.ParametersCollection.Add("lng", Longitude.Value.ToString("R", CultureInfo.InvariantCulture));
            if (Date != null) query.ParametersCollection.Add("date", Date);
            if (Addresses.HasValue) query.ParametersCollection.Add("addresses", Addresses.Value ? "true" : "false");
            if (Orders.HasValue) query.ParametersCollection.Add("orders", Orders.Value ? "true" : "false");
            if (ScheduledStart != null) query.ParametersCollection.Add("scheduled_start", ScheduledStart);
            if (ScheduledEnd != null) query.ParametersCollection.Add("scheduled_end", ScheduledEnd);
            if (AddressesCount.HasValue) query.ParametersCollection.Add("addresses_count", AddressesCount.Value ? "true" : "false");
            if (OrdersCount.HasValue) query.ParametersCollection.Add("orders_count", OrdersCount.Value ? "true" : "false");
            return query;
        }
    }
}