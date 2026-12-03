using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK;
using Route4MeSDK.QueryTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    internal static class ExplicitNumericRequestContent
    {
        internal static HttpContent Create(SaveAddressBarcodesParameters parameters)
        {
            if (parameters?.Barcodes == null || !parameters.Barcodes.Any(barcode => barcode != null &&
                ((barcode.HasLatitude && barcode.Latitude == 0) ||
                 (barcode.HasLongitude && barcode.Longitude == 0) ||
                 (barcode.HasTimestampDate && barcode.TimestampDate == 0) ||
                 (barcode.HasTimestampUtc && barcode.TimestampUtc == 0)))) return null;

            var body = ReadBody(R4MeUtils.SerializeObjectToJson(parameters));
            if (parameters.Barcodes != null)
                for (var index = 0; index < parameters.Barcodes.Length; index++)
                {
                    var barcode = parameters.Barcodes[index];
                    if (barcode == null) continue;
                    var item = (JObject)body["barcodes"][index];
                    if (barcode.HasLatitude) item["lat"] = barcode.Latitude;
                    if (barcode.HasLongitude) item["lan"] = barcode.Longitude;
                    if (barcode.HasTimestampDate) item["timestamp_date"] = barcode.TimestampDate;
                    if (barcode.HasTimestampUtc) item["timestamp_utc"] = barcode.TimestampUtc;
                }
            return Create(body);
        }

        internal static HttpContent Create(DynamicInsertRequest parameters)
        {
            if (parameters == null || !parameters.HasMaxIncreasePercentAllowed ||
                parameters.MaxIncreasePercentAllowed != 0) return null;

            var body = ReadBody(R4MeUtils.SerializeObjectToJson(parameters));
            if (parameters.HasMaxIncreasePercentAllowed)
                body["max_increase_percent_allowed"] = parameters.MaxIncreasePercentAllowed;
            return Create(body);
        }

        private static HttpContent Create(JObject body)
        {
            return new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json");
        }

        private static JObject ReadBody(string json)
        {
            using (var text = new StringReader(json))
            using (var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None })
                return JObject.Load(reader);
        }
    }
}