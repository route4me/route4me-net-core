using System.Collections.Generic;
using System.IO;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    internal static class AddressBookGroupsResponseReader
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
                    if (!(token is JObject response)) throw new JsonSerializationException("The address-book groups response must be a JSON object.");
                    if (reader.Read()) throw new JsonSerializationException("The address-book groups response has trailing content.");
                    var results = response["results"];
                    if (results != null && results.Type != JTokenType.Null)
                    {
                        if (!(results is JArray groups)) throw new JsonSerializationException("Address-book group results must be an array or null.");
                        foreach (var group in groups)
                        {
                            if (!(group is JObject)) throw new JsonSerializationException("Each address-book group result must be an object.");
                            var filter = group["filter"];
                            if (filter != null && filter.Type != JTokenType.Null && !(filter is JObject))
                                throw new JsonSerializationException("An address-book group filter must be an object or null.");
                        }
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