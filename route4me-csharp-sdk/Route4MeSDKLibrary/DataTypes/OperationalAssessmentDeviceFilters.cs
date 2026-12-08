namespace Route4MeSDKLibrary.DataTypes
{
    /// <summary>Optional timestamp and offset filters for OA member device reads.</summary>
    public class OperationalAssessmentDeviceFilters
    {
        public long? Offset { get; set; }
        public long? CreatedTimeFromTs { get; set; }
        public long? CreatedTimeTrimTs { get; set; }
        public long? LastMovedAtFromTs { get; set; }
        public long? LastMovedAtTrimTs { get; set; }
        public long? LastPositionReceivedFromTs { get; set; }
        public long? LastPositionReceivedTrimTs { get; set; }
    }

    /// <summary>Additional search and limit filters for an OA member device collection.</summary>
    public sealed class OperationalAssessmentDeviceListFilters : OperationalAssessmentDeviceFilters
    {
        public string Search { get; set; }
        public long? Limit { get; set; }
    }
}
