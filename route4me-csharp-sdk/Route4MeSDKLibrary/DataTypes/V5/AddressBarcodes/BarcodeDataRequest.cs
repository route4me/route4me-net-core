using System.Runtime.Serialization;

using Route4MeSDK.QueryTypes;

namespace Route4MeSDK.DataTypes.V5
{
    /// <summary>
    ///     Barcode data request
    /// </summary>
    [DataContract]
    public class BarcodeDataRequest : GenericParameters
    {
        /// <summary>
        ///     Barcode
        /// </summary>
        [DataMember(Name = "barcode", EmitDefaultValue = false)]
        public string Barcode { get; set; }

        /// <summary>
        ///     Scan type
        /// </summary>
        [DataMember(Name = "scan_type", EmitDefaultValue = false)]
        public string ScanType { get; set; }

        /// <summary>
        ///     Latitude
        /// </summary>
        [DataMember(Name = "lat", EmitDefaultValue = false)]
        public double Latitude
        {
            get => _latitude;
            set
            {
                _latitude = value;
                HasLatitude = true;
            }
        }

        private double _latitude;
        internal bool HasLatitude { get; private set; }

        /// <summary>
        ///     Longitude
        /// </summary>
        [DataMember(Name = "lan", EmitDefaultValue = false)]
        public double Longitude
        {
            get => _longitude;
            set
            {
                _longitude = value;
                HasLongitude = true;
            }
        }

        private double _longitude;
        internal bool HasLongitude { get; private set; }

        /// <summary>
        ///     Date
        /// </summary>
        [DataMember(Name = "timestamp_date", EmitDefaultValue = false)]
        public long TimestampDate
        {
            get => _timestampDate;
            set
            {
                _timestampDate = value;
                HasTimestampDate = true;
            }
        }

        private long _timestampDate;
        internal bool HasTimestampDate { get; private set; }

        /// <summary>
        ///     UTC data
        /// </summary>
        [DataMember(Name = "timestamp_utc", EmitDefaultValue = false)]
        public long TimestampUtc
        {
            get => _timestampUtc;
            set
            {
                _timestampUtc = value;
                HasTimestampUtc = true;
            }
        }

        private long _timestampUtc;
        internal bool HasTimestampUtc { get; private set; }

        /// <summary>
        ///     Scanned at
        /// </summary>
        [DataMember(Name = "scanned_at", EmitDefaultValue = false)]
        public string ScannedAt { get; set; }
    }
}