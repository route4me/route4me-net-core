using System;
using Newtonsoft.Json.Linq;

namespace Route4MeSDKLibrary.DataTypes
{
    /// <summary>A report returned a service error object with a code, message and optional details.</summary>
    public sealed class AssessmentAnalysisException : InvalidOperationException
    {
        public JObject Response { get; }

        internal AssessmentAnalysisException(JObject response)
            : base((string)response["code"] + ": " + (string)response["error"])
        {
            Response = response;
        }
    }
}
