using System;
using System.IO;
using System.Text;

using Newtonsoft.Json;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    // Only the single-review endpoints select this reader. Public model contracts stay unchanged.
    internal sealed class DriverReviewReadResponse
    {
        internal DriverReviewResponse Response { get; private set; }

        internal static DriverReviewReadResponse Read(Stream stream, bool useNewtonJson)
        {
            string text;
            using (var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true))
                text = reader.ReadToEnd();

            if (IsBareReview(text, useNewtonJson)) text = "{\"data\":" + text + "}";

            // Reuse the endpoint's original decoder, without normalizing field values or model metadata.
            using (var input = new MemoryStream(Encoding.UTF8.GetBytes(text)))
            {
                var response = useNewtonJson
                    ? input.ReadObjectNew<DriverReviewResponse>()
                    : input.ReadObject<DriverReviewResponse>();
                return response == null ? null : new DriverReviewReadResponse { Response = response };
            }
        }

        private static bool IsBareReview(string text, bool useNewtonJson)
        {
            var comparison = useNewtonJson ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            bool hasRatingId = false;
            bool hasErrorEnvelope = false;
            using (var input = new StringReader(text))
            using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
            {
                if (!reader.Read() || reader.TokenType != JsonToken.StartObject) return false;
                while (reader.Read() && reader.TokenType != JsonToken.EndObject)
                {
                    if (reader.TokenType != JsonToken.PropertyName) continue;
                    string name = (string)reader.Value;
                    if (string.Equals(name, "data", comparison)) return false;
                    if (string.Equals(name, "rating_id", comparison)) hasRatingId = true;
                    if (string.Equals(name, "status", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(name, "messages", StringComparison.OrdinalIgnoreCase))
                        hasErrorEnvelope = true;
                    if (!reader.Read()) return false;
                    reader.Skip();
                }
            }
            return hasRatingId && !hasErrorEnvelope;
        }
    }
}