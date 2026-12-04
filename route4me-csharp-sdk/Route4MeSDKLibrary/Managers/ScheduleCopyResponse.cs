using System;

using Newtonsoft.Json;

using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    // Read the documented boolean and preserve support for the legacy status object.
    [JsonConverter(typeof(ScheduleCopyResponse.Converter))]
    internal sealed class ScheduleCopyResponse
    {
        public StatusResponse Value { get; }

        private ScheduleCopyResponse(StatusResponse value)
        {
            Value = value;
        }

        private sealed class Converter : JsonConverter<ScheduleCopyResponse>
        {
            public override bool CanWrite => false;

            public override ScheduleCopyResponse ReadJson(JsonReader reader, Type objectType, ScheduleCopyResponse existingValue,
                bool hasExistingValue, JsonSerializer serializer)
            {
                var status = reader.TokenType == JsonToken.Boolean
                    ? new StatusResponse { Status = (bool)reader.Value }
                    : serializer.Deserialize<StatusResponse>(reader);
                return new ScheduleCopyResponse(status);
            }

            public override void WriteJson(JsonWriter writer, ScheduleCopyResponse value, JsonSerializer serializer)
            {
                throw new NotSupportedException();
            }
        }
    }
}