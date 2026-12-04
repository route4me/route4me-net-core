using System.Runtime.Serialization;

namespace Route4MeSDKLibrary.DataTypes.V5.Activities
{
    /// <summary>A page from the V5 account activity feed.</summary>
    [DataContract]
    public sealed class ActivityFeedPage
    {
        /// <summary>Activities in this page. An omitted collection remains null.</summary>
        [DataMember(Name = "results", EmitDefaultValue = false)]
        public ActivityFeedEntry[] Results { get; set; }

        /// <summary>Total number of matching activities when supplied.</summary>
        [DataMember(Name = "total", EmitDefaultValue = false)]
        public long? Total { get; set; }
    }

    /// <summary>A recorded account activity.</summary>
    [DataContract]
    public sealed class ActivityFeedEntry
    {
        /// <summary>Activity identifier.</summary>
        [DataMember(Name = "activity_id", EmitDefaultValue = false)]
        public string ActivityId { get; set; }

        /// <summary>Member identifier.</summary>
        [DataMember(Name = "member_id", EmitDefaultValue = false)]
        public long? MemberId { get; set; }

        /// <summary>Timestamp supplied by the service.</summary>
        [DataMember(Name = "activity_timestamp", EmitDefaultValue = false)]
        public decimal? ActivityTimestamp { get; set; }

        /// <summary>Type of activity.</summary>
        [DataMember(Name = "activity_type", EmitDefaultValue = false)]
        public string ActivityType { get; set; }

        /// <summary>Activity message.</summary>
        [DataMember(Name = "activity_message", EmitDefaultValue = false)]
        public string ActivityMessage { get; set; }

        /// <summary>Related route identifier.</summary>
        [DataMember(Name = "route_id", EmitDefaultValue = false)]
        public string RouteId { get; set; }

        /// <summary>Related route destination identifier.</summary>
        [DataMember(Name = "route_destination_id", EmitDefaultValue = false)]
        public decimal? RouteDestinationId { get; set; }

        /// <summary>Related note identifier.</summary>
        [DataMember(Name = "note_id", EmitDefaultValue = false)]
        public string NoteId { get; set; }

        /// <summary>Details of the member associated with the activity.</summary>
        [DataMember(Name = "member", EmitDefaultValue = false)]
        public ActivityFeedMember Member { get; set; }
    }

    /// <summary>The member associated with a V5 activity.</summary>
    [DataContract]
    public sealed class ActivityFeedMember
    {
        /// <summary>Member identifier.</summary>
        [DataMember(Name = "member_id", EmitDefaultValue = false)]
        public decimal? MemberId { get; set; }

        /// <summary>Member first name.</summary>
        [DataMember(Name = "member_first_name", EmitDefaultValue = false)]
        public string FirstName { get; set; }

        /// <summary>Member last name.</summary>
        [DataMember(Name = "member_last_name", EmitDefaultValue = false)]
        public string LastName { get; set; }

        /// <summary>Member email address.</summary>
        [DataMember(Name = "member_email", EmitDefaultValue = false)]
        public string Email { get; set; }
    }
}