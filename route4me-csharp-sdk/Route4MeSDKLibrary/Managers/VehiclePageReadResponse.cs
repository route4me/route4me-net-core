using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Xml;

using Newtonsoft.Json;

using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    // Used only by the V5 /vehicles/paginate methods; public response contracts stay unchanged.
    [JsonConverter(typeof(VehiclePageReadResponseConverter))]
    internal sealed class VehiclePageReadResponse
    {
        internal VehiclePageReadResponse(VehiclesResponse page)
        {
            Page = page;
        }

        internal VehiclesResponse Page { get; }

        internal static VehiclePageReadResponse Read(Stream stream)
        {
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(stream, XmlDictionaryReaderQuotas.Max))
            {
                reader.MoveToContent();
                var settings = new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true };
                if (reader.GetAttribute("type") == "object")
                {
                    var parser = new DataContractJsonSerializer(typeof(VehiclesResponse), settings);
                    return new VehiclePageReadResponse((VehiclesResponse)parser.ReadObject(reader));
                }

                var arrayParser = new DataContractJsonSerializer(typeof(Vehicle[]), settings);
                var vehicles = (Vehicle[])arrayParser.ReadObject(reader);
                return vehicles == null ? null : new VehiclePageReadResponse(new VehiclesResponse { Data = vehicles });
            }
        }
    }

    internal sealed class VehiclePageReadResponseConverter : JsonConverter
    {
        public override bool CanWrite => false;

        public override bool CanConvert(Type objectType)
        {
            return objectType == typeof(VehiclePageReadResponse);
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null) return null;
            if (reader.TokenType == JsonToken.StartArray)
            {
                var vehicles = serializer.Deserialize<Vehicle[]>(reader);
                return new VehiclePageReadResponse(new VehiclesResponse { Data = vehicles });
            }

            var page = serializer.Deserialize<VehiclesResponse>(reader);
            return page == null ? null : new VehiclePageReadResponse(page);
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            throw new NotSupportedException("This internal response is read-only.");
        }
    }
}