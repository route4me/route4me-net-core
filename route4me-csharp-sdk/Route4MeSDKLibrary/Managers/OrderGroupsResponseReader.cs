using System.Collections.Generic;
using System.IO;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    internal static class OrderGroupsResponseReader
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
                    if (!(token is JObject response)) throw new JsonSerializationException("The order groups response must be a JSON object.");
                    if (reader.Read()) throw new JsonSerializationException("The order groups response has trailing content.");
                    var data = response["data"];
                    if (data != null && data.Type != JTokenType.Null)
                    {
                        if (!(data is JObject)) throw new JsonSerializationException("Order groups data must be an object or null.");
                        var items = data["items"];
                        if (items != null && items.Type != JTokenType.Null && !(items is JArray))
                            throw new JsonSerializationException("Order groups items must be an array or null.");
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