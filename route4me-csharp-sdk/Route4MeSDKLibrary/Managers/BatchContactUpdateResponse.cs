using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    internal static class BatchContactUpdateResponse
    {
        internal static AddressBookContact[] Read(string text, out ResultResponse error)
        {
            error = null;
            try
            {
                var contactsJson = text ?? string.Empty;
                using (var input = new StringReader(contactsJson))
                using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                {
                    if (reader.Read() && reader.TokenType == JsonToken.StartObject)
                    {
                        var envelope = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                        if (reader.Read()) throw new JsonSerializationException("The batch contact update response has trailing content.");
                        var results = envelope.Property("results");
                        if (results == null) throw new JsonSerializationException("The batch contact update response must contain results.");
                        if (results.Value.Type == JTokenType.Null) return null;
                        if (!(results.Value is JArray)) throw new JsonSerializationException("Batch contact update results must be an array or null.");
                        contactsJson = results.Value.ToString(Formatting.None);
                    }
                }
                // Keep the existing DTO resolver and legacy contact normalization for both shapes.
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(contactsJson)))
                    return stream.ReadObjectNew<AddressBookContact[]>();
            }
            catch (Exception exception)
            {
                error = new ResultResponse
                {
                    Status = false,
                    Messages = new Dictionary<string, string[]> { { "Error", new[] { exception.Message } } }
                };
                if (exception.InnerException != null)
                    error.Messages.Add("InnerException Error", new[] { exception.InnerException.Message });
                return null;
            }
        }
    }
}