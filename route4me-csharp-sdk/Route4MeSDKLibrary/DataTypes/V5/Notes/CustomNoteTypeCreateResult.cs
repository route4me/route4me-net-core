using System.Runtime.Serialization;

namespace Route4MeSDK.DataTypes.V5.Notes
{
    /// <summary>Response to creating a definition on the V5 custom-note-type resource.</summary>
    [DataContract]
    public sealed class CustomNoteTypeCreateResult
    {
        /// <summary>Result reported by the service, if supplied.</summary>
        [DataMember(Name = "result", EmitDefaultValue = false)]
        public string Result { get; set; }

        /// <summary>Number of affected records reported by the service, if supplied.</summary>
        [DataMember(Name = "affected", EmitDefaultValue = false)]
        public int? Affected { get; set; }

        /// <summary>Note type name when the service echoes the definition.</summary>
        [DataMember(Name = "type", EmitDefaultValue = false)]
        public string Type { get; set; }

        /// <summary>Note type values when the service echoes the definition.</summary>
        [DataMember(Name = "values", EmitDefaultValue = false)]
        public string[] Values { get; set; }
    }
}