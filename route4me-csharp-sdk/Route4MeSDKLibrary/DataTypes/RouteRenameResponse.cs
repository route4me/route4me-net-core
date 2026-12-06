using System.Runtime.Serialization;

namespace Route4MeSDK.DataTypes
{
    /// <summary>The independently reported fields of the dedicated route-rename response.</summary>
    [DataContract]
    public sealed class RouteRenameResponse
    {
        /// <summary>The optional success flag, as published by the Java client. Missing/null remains null.</summary>
        [DataMember(Name = "success", EmitDefaultValue = false)]
        public bool? Success { get; set; }

        /// <summary>The optional status flag, as published by the Python client. It does not replace Success.</summary>
        [DataMember(Name = "status", EmitDefaultValue = false)]
        public bool? Status { get; set; }

        /// <summary>The optional API error text. Do not print it without reviewing it for sensitive data.</summary>
        [DataMember(Name = "error", EmitDefaultValue = false)]
        public string Error { get; set; }
    }
}