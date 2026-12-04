using System.Runtime.Serialization;

namespace Route4MeSDKLibrary.DataTypes.V5.Orders
{
    /// <summary>
    /// Response from GET /order-custom-user-fields.
    /// </summary>
    [DataContract]
    public sealed class OrderCustomUserFieldsResponse
    {
        /// <summary>The custom order field definitions returned by the service.</summary>
        [DataMember(Name = "data", EmitDefaultValue = false)]
        public OrderCustomUserField[] Data { get; set; }
    }

    /// <summary>
    /// A numeric-ID custom order field from the top-level V5 resource.
    /// </summary>
    [DataContract]
    public sealed class OrderCustomUserField
    {
        /// <summary>The field identifier, or null when it was not returned.</summary>
        [DataMember(Name = "order_custom_field_id", EmitDefaultValue = false)]
        public long? OrderCustomFieldId { get; set; }

        /// <summary>The field name.</summary>
        [DataMember(Name = "order_custom_field_name", EmitDefaultValue = false)]
        public string OrderCustomFieldName { get; set; }

        /// <summary>The field label.</summary>
        [DataMember(Name = "order_custom_field_label", EmitDefaultValue = false)]
        public string OrderCustomFieldLabel { get; set; }

        /// <summary>The field type.</summary>
        [DataMember(Name = "order_custom_field_type", EmitDefaultValue = false)]
        public string OrderCustomFieldType { get; set; }

        /// <summary>The account owner's member identifier, or null when it was not returned.</summary>
        [DataMember(Name = "root_owner_member_id", EmitDefaultValue = false)]
        public long? RootOwnerMemberId { get; set; }

        /// <summary>The string array defined by the GET response's ResponseOne contract.</summary>
        [DataMember(Name = "order_custom_field_type_info", EmitDefaultValue = false)]
        public string[] OrderCustomFieldTypeInfo { get; set; }
    }
}