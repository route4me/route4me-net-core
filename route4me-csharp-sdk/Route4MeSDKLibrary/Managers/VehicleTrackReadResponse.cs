using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Text;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    // Endpoint-only wire reader; public model serialization contracts remain unchanged.
    internal sealed class VehicleTrackReadResponse
    {
        private VehicleTrackItem[] Data { get; set; }

        internal VehicleTrackResponse ToResponse() => VehicleTrackResponse.FromTrackData(Data);

        internal static VehicleTrackReadResponse Read(Stream stream)
        {
            using (var textReader = new StreamReader(stream, Encoding.UTF8, true, 1024, true))
            using (var reader = new JsonTextReader(textReader) { DateParseHandling = DateParseHandling.None })
            {
                if (!reader.Read()) throw new SerializationException("Expected a vehicle track response.");
                VehicleTrackReadResponse result = null;
                if (reader.TokenType != JsonToken.Null)
                {
                    if (reader.TokenType != JsonToken.StartObject)
                        throw new SerializationException("Expected a vehicle track response object.");

                    result = new VehicleTrackReadResponse();
                    var hasData = false;
                    while (reader.Read() && reader.TokenType != JsonToken.EndObject)
                    {
                        if (reader.TokenType != JsonToken.PropertyName)
                            throw new SerializationException("Expected a vehicle track response member.");
                        var name = (string)reader.Value;
                        if (!reader.Read()) throw new SerializationException("Incomplete vehicle track response.");
                        if (name == "data")
                        {
                            if (hasData) throw new SerializationException("Duplicate vehicle track data member.");
                            hasData = true;
                            result.Data = ReadPoints(reader);
                        }
                        else
                            reader.Skip();
                    }
                    if (reader.TokenType != JsonToken.EndObject)
                        throw new SerializationException("Incomplete vehicle track response.");
                }
                if (reader.Read()) throw new SerializationException("Unexpected content after vehicle track response.");
                return result;
            }
        }

        private static VehicleTrackItem[] ReadPoints(JsonTextReader reader)
        {
            if (reader.TokenType == JsonToken.Null) return null;
            if (reader.TokenType != JsonToken.StartArray)
                throw new SerializationException("Expected a vehicle track data array.");
            var points = new List<VehicleTrackItem>();
            while (reader.Read() && reader.TokenType != JsonToken.EndArray)
            {
                points.Add(reader.TokenType == JsonToken.Null ? null : ReadPoint(reader));
            }
            if (reader.TokenType != JsonToken.EndArray)
                throw new SerializationException("Incomplete vehicle track data array.");
            return points.ToArray();
        }

        private static VehicleTrackItem ReadPoint(JsonTextReader reader)
        {
            var point = JObject.Load(reader);
            // Preserve explicit legacy null/zero values and ignore shadowed mapped aliases.
            CopyField(point, "vehicle_id", nameof(VehicleTrackItem.VehicleId));
            CopyField(point, "member_id", nameof(VehicleTrackItem.MemberId));
            CopyField(point, "lat", nameof(VehicleTrackItem.Latitude));
            CopyField(point, "lng", nameof(VehicleTrackItem.Longitude));
            CopyField(point, "altitude", nameof(VehicleTrackItem.Altitude));
            CopyField(point, "speed", nameof(VehicleTrackItem.Speed));
            CopyField(point, "timestamp", nameof(VehicleTrackItem.Timestamp));

            // Reuse the original point reader's numeric conversions and inherited state.
            using (var stream = new MemoryStream())
            {
                using (var writer = new JsonTextWriter(new StreamWriter(stream, new UTF8Encoding(false), 1024, true)))
                {
                    point.WriteTo(writer);
                    writer.Flush();
                }
                stream.Position = 0;
                return stream.ReadObject<VehicleTrackItem>();
            }
        }

        private static void CopyField(JObject point, string mappedName, string legacyName)
        {
            if (point.Property(legacyName) == null && point.TryGetValue(mappedName, out var value))
                point.Add(legacyName, value.DeepClone());
        }
    }
}