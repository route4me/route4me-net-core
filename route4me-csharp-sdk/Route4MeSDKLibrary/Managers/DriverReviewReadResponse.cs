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

            bool bare = IsBareReview(text, useNewtonJson);
            if (useNewtonJson)
            {
                // Preserve the stream decoder's exact boolean-literal normalization.
                if (text == "true" || text == "false") text = "{\"status\":" + text + "}";
                var response = bare
                    ? new DriverReviewResponse { Data = R4MeUtils.ReadObjectNew<DriverReview>(text) }
                    : R4MeUtils.ReadObjectNew<DriverReviewResponse>(text);
                return response == null ? null : new DriverReviewReadResponse { Response = response };
            }

            if (bare) text = "{\"data\":" + text + "}";

            // Keep the original DataContract decoder and envelope parsing behavior for write responses.
            using (var input = new MemoryStream(Encoding.UTF8.GetBytes(text)))
            {
                var response = input.ReadObject<DriverReviewResponse>();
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