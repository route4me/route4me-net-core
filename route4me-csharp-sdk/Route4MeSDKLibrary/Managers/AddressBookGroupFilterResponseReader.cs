using System.Collections.Generic;
using System.IO;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    internal static class AddressBookGroupFilterResponseReader
    {
        internal static JObject Read(string text, out ResultResponse error)
        {
            error = null;
            try
            {
                using (var input = new StringReader(text ?? string.Empty))
                using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                {
                    var token = JToken.ReadFrom(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                    if (!(token is JObject response)) throw new JsonSerializationException("The group-filter response must be a JSON object.");
                    if (reader.Read()) throw new JsonSerializationException("The group-filter response has trailing content.");
                    var results = response["results"];
                    if (results != null && results.Type != JTokenType.Null)
                    {
                        if (!(results is JArray contacts)) throw new JsonSerializationException("Group-filter results must be an array or null.");
                        foreach (var contact in contacts)
                            if (!(contact is JObject)) throw new JsonSerializationException("Each group-filter contact must be an object.");
                    }
                    return response;
                }
            }
            catch (JsonException exception)
            {
                error = new ResultResponse
                {
                    Status = false,
                    Messages = new Dictionary<string, string[]> { { "Error", new[] { exception.Message } } }
                };
                return null;
            }
        }
    }
}