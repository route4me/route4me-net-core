using System;
using System.IO;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDKLibrary.DataTypes.V5.OptimizationProfiles;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>
    /// Runs one explicitly selected operation on an existing optimization profile.
    /// </summary>
    public static class OptimizationProfileExample
    {
        /// <summary>
        /// Uses ROUTE4ME_API_KEY and the existing synchronous SDK methods.
        /// </summary>
        /// <param name="args">Command, operation, existing profile ID, and an update JSON file when required.</param>
        /// <returns>Zero on success, one on request failure, or two for invalid input or missing credentials.</returns>
        public static int Run(string[] args)
        {
            if (args?.Length == 2 && args[0] == "optimization-profile" && args[1] == "--help")
            {
                PrintUsage();
                return 0;
            }

            if (args == null || args.Length < 3 || args[0] != "optimization-profile" ||
                (args[1] != "get" && args[1] != "update" && args[1] != "delete") ||
                args.Length != (args[1] == "update" ? 4 : 3) ||
                !IsUsableId(args[2]))
            {
                PrintUsage();
                return 2;
            }

            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before using optimization profiles.");
                return 2;
            }

            OptimizationProfileCreateRequest request = null;
            if (args[1] == "update" && !TryReadUpdateRequest(args[3], out request))
            {
                Console.Error.WriteLine("Use a readable JSON object with explicit is_default and fields preserved by OptimizationProfileCreateRequest.");
                return 2;
            }

            try
            {
                // SDK methods concatenate this argument into the path, so encode the raw ID once.
                string profileId = Uri.EscapeDataString(args[2]);
                var manager = new OptimizationProfileManagerV5(apiKey);
                if (args[1] == "delete")
                {
                    bool deleted = manager.DeleteOptimizationProfile(profileId, out var error);
                    if (!deleted || error != null) return RequestFailed();
                    Console.WriteLine("Optimization profile deleted.");
                    return 0;
                }

                Route4MeSDK.DataTypes.V5.ResultResponse resultResponse;
                var profile = args[1] == "get"
                    ? manager.GetOptimizationProfileById(profileId, out resultResponse)
                    : manager.UpdateOptimizationProfile(profileId, request, out resultResponse);
                if (resultResponse != null || string.IsNullOrWhiteSpace(profile?.OptimizationProfileId))
                    return RequestFailed();

                Console.WriteLine(args[1] == "get" ? "Optimization profile retrieved." : "Optimization profile updated.");
                Console.WriteLine($"Profile ID: {profile.OptimizationProfileId}");
                Console.WriteLine($"Profile name: {profile.ProfileName}");
                return 0;
            }
            catch (Exception)
            {
                return RequestFailed();
            }
        }

        private static bool IsUsableId(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id.StartsWith("--", StringComparison.Ordinal)) return false;
            foreach (var segment in id.Split('/', '\\'))
            {
                if (segment == "." || segment == "..") return false;
            }
            return true;
        }

        private static bool TryReadUpdateRequest(string path, out OptimizationProfileCreateRequest request)
        {
            request = null;
            try
            {
                JObject payload;
                using (var input = File.OpenText(path))
                using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                {
                    payload = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                    if (reader.Read()) return false;
                }
                if (payload["is_default"]?.Type != JTokenType.Boolean) return false;

                var serializer = JsonSerializer.Create(new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error });
                request = payload.ToObject<OptimizationProfileCreateRequest>(serializer);
                // Reject silent omission, coercion, or extra defaults in the SDK's actual update body.
                var wire = JsonConvert.DeserializeObject<JObject>(R4MeUtils.SerializeObjectToJson(request, (string[])null),
                    new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
                return JToken.DeepEquals(payload, wire);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                          error is JsonException || error is ArgumentException || error is NotSupportedException)
            {
                return false;
            }
        }

        private static int RequestFailed()
        {
            Console.Error.WriteLine("Unable to complete the optimization profile operation.");
            return 1;
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine("Usage: optimization-profile get <existing-id>");
            Console.Error.WriteLine("       optimization-profile update <existing-id> <json-file>");
            Console.Error.WriteLine("       optimization-profile delete <existing-id>");
            Console.Error.WriteLine("Update changes the selected profile; delete removes it. Supply a raw existing ID, not a URL-encoded ID.");
        }
    }
}