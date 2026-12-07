using System;
using System.Reflection;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

using Route4MeSDK;

using Route4MeSDKLibrary.DataTypes.V5.Schedules;

namespace Route4MeSDKLibrary.Managers
{
    // These adapters are selected only by named schedule endpoints. Public model and outbound contracts stay unchanged.
    [JsonConverter(typeof(ScheduleReadResponseConverter))]
    internal sealed class ScheduleReadResponse
    {
        public ScheduleList Response { get; set; }
    }

    [JsonConverter(typeof(ScheduleReadResponseConverter))]
    internal sealed class RouteScheduleReadResponse
    {
        public RouteScheduleResponse Response { get; set; }
    }

    internal sealed class ScheduleReadResponseConverter : JsonConverter
    {
        public override bool CanWrite => false;

        public override bool CanConvert(Type objectType)
        {
            return objectType == typeof(ScheduleReadResponse) || objectType == typeof(RouteScheduleReadResponse);
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            var originalResolver = serializer.ContractResolver;
            var originalDateHandling = reader.DateParseHandling;
            try
            {
                // Preserve a returned string verbatim; the legacy array reader restores its own date handling.
                reader.DateParseHandling = DateParseHandling.None;
                serializer.ContractResolver = new ScheduleReadResolver(originalDateHandling);
                if (objectType == typeof(RouteScheduleReadResponse))
                    return new RouteScheduleReadResponse { Response = serializer.Deserialize<RouteScheduleResponse>(reader) };
                return new ScheduleReadResponse { Response = serializer.Deserialize<ScheduleList>(reader) };
            }
            finally
            {
                serializer.ContractResolver = originalResolver;
                reader.DateParseHandling = originalDateHandling;
            }
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            throw new NotSupportedException();
        }

        private sealed class ScheduleReadResolver : DataContractResolver
        {
            private readonly DateParseHandling _arrayDateHandling;

            public ScheduleReadResolver(DateParseHandling arrayDateHandling)
            {
                _arrayDateHandling = arrayDateHandling;
            }

            protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
            {
                var property = base.CreateProperty(member, memberSerialization);
                if (member.DeclaringType == typeof(Schedule) && member.Name == nameof(Schedule.ScheduleData))
                {
                    property.PropertyType = typeof(ScheduleValue);
                    property.Converter = new ScheduleValueConverter(_arrayDateHandling);
                    property.ValueProvider = new ScheduleValueProvider();
                }
                return property;
            }
        }

        private sealed class ScheduleValue
        {
            public JArray Array { get; set; }
            public string Json { get; set; }
        }

        private sealed class ScheduleValueProvider : IValueProvider
        {
            public object GetValue(object target)
            {
                var schedule = (Schedule)target;
                return schedule.ScheduleData == null && schedule.ScheduleJson == null
                    ? null
                    : new ScheduleValue { Array = schedule.ScheduleData, Json = schedule.ScheduleJson };
            }

            public void SetValue(object target, object value)
            {
                var schedule = (Schedule)target;
                var decoded = (ScheduleValue)value;
                schedule.ScheduleData = decoded?.Array;
                schedule.ScheduleJson = decoded?.Json;
            }
        }

        private sealed class ScheduleValueConverter : JsonConverter
        {
            private readonly DateParseHandling _arrayDateHandling;

            public ScheduleValueConverter(DateParseHandling arrayDateHandling)
            {
                _arrayDateHandling = arrayDateHandling;
            }

            public override bool CanWrite => false;

            public override bool CanConvert(Type objectType)
            {
                return objectType == typeof(ScheduleValue);
            }

            public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
            {
                if (reader.TokenType == JsonToken.Null) return null;
                if (reader.TokenType == JsonToken.String) return new ScheduleValue { Json = (string)reader.Value };
                var previous = reader.DateParseHandling;
                try
                {
                    reader.DateParseHandling = _arrayDateHandling;
                    return new ScheduleValue { Array = JArray.Load(reader) };
                }
                finally
                {
                    reader.DateParseHandling = previous;
                }
            }

            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                throw new NotSupportedException();
            }
        }
    }
}