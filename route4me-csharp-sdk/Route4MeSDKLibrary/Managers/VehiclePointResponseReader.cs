using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Text;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK;

namespace Route4MeSDKLibrary.Managers
{
    // Shared only by vehicle-point endpoints; public serialization contracts stay unchanged.
    internal static class VehiclePointResponseReader
    {
        internal static TResponse Read<TItem, TResponse>(Stream stream,
            IReadOnlyDictionary<string, string> aliases,
            Func<TItem[], TResponse> createResponse,
            string responseName)
            where TItem : class
            where TResponse : class
        {
            using (var textReader = new StreamReader(stream, Encoding.UTF8, true, 1024, true))
            using (var reader = new JsonTextReader(textReader) { DateParseHandling = DateParseHandling.None })
            {
                if (!reader.Read()) throw new SerializationException($"Expected a {responseName} response.");
                var isNull = reader.TokenType == JsonToken.Null;
                TItem[] data = null;
                if (!isNull)
                {
                    if (reader.TokenType != JsonToken.StartObject)
                        throw new SerializationException($"Expected a {responseName} response object.");

                    var hasData = false;
                    while (reader.Read() && reader.TokenType != JsonToken.EndObject)
                    {
                        if (reader.TokenType != JsonToken.PropertyName)
                            throw new SerializationException($"Expected a {responseName} response member.");
                        var name = (string)reader.Value;
                        if (!reader.Read()) throw new SerializationException($"Incomplete {responseName} response.");
                        if (name == "data")
                        {
                            if (hasData) throw new SerializationException($"Duplicate {responseName} data member.");
                            hasData = true;
                            data = ReadPoints<TItem>(reader, aliases, responseName);
                        }
                        else
                            reader.Skip();
                    }
                    if (reader.TokenType != JsonToken.EndObject)
                        throw new SerializationException($"Incomplete {responseName} response.");
                }
                if (reader.Read()) throw new SerializationException($"Unexpected content after {responseName} response.");
                return isNull ? null : createResponse(data);
            }
        }

        private static TItem[] ReadPoints<TItem>(JsonTextReader reader,
            IReadOnlyDictionary<string, string> aliases, string responseName)
            where TItem : class
        {
            if (reader.TokenType == JsonToken.Null) return null;
            if (reader.TokenType != JsonToken.StartArray)
                throw new SerializationException($"Expected a {responseName} data array.");
            var points = new List<TItem>();
            while (reader.Read() && reader.TokenType != JsonToken.EndArray)
            {
                points.Add(reader.TokenType == JsonToken.Null ? null : ReadPoint<TItem>(reader, aliases));
            }
            if (reader.TokenType != JsonToken.EndArray)
                throw new SerializationException($"Incomplete {responseName} data array.");
            return points.ToArray();
        }

        private static TItem ReadPoint<TItem>(JsonTextReader reader, IReadOnlyDictionary<string, string> aliases)
        {
            var point = JObject.Load(reader);
            // Preserve explicit legacy null/zero values and ignore shadowed mapped aliases.
            foreach (var alias in aliases)
            {
                if (point.Property(alias.Value) == null && point.TryGetValue(alias.Key, out var value))
                    point.Add(alias.Value, value.DeepClone());
            }

            // Reuse the original point reader's numeric conversions and inherited state.
            using (var stream = new MemoryStream())
            {
                using (var writer = new JsonTextWriter(new StreamWriter(stream, new UTF8Encoding(false), 1024, true)))
                {
                    point.WriteTo(writer);
                    writer.Flush();
                }
                stream.Position = 0;
                return stream.ReadObject<TItem>();
            }
        }
    }
}