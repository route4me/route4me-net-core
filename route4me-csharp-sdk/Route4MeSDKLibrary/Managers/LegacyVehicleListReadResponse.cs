using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;

using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    // Only the obsolete vehicle-list endpoints select this adapter.
    internal sealed class LegacyVehicleListReadResponse
    {
        internal Vehicle[] Data { get; private set; }

        internal static LegacyVehicleListReadResponse Read(Stream stream)
        {
            var settings = new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true };
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(stream, XmlDictionaryReaderQuotas.Max))
            {
                reader.MoveToContent();
                if (reader.GetAttribute("type") == "object")
                {
                    var serializer = new DataContractJsonSerializer(typeof(Envelope), settings);
                    var envelope = (Envelope)serializer.ReadObject(reader);
                    if (!envelope.HasData) throw new SerializationException("The vehicle list envelope has no data member.");
                    return new LegacyVehicleListReadResponse { Data = envelope.Data };
                }

                var arraySerializer = new DataContractJsonSerializer(typeof(Vehicle[]), settings);
                return new LegacyVehicleListReadResponse { Data = (Vehicle[])arraySerializer.ReadObject(reader) };
            }
        }

        [DataContract]
        private sealed class Envelope
        {
            private Vehicle[] _data;

            internal bool HasData { get; private set; }

            [DataMember(Name = "data")]
            internal Vehicle[] Data
            {
                get => _data;
                set
                {
                    _data = value;
                    HasData = true;
                }
            }
        }
    }
}