using System;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes.V5;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>Reads member configuration without printing keys, values, or error details.</summary>
    public static class MemberConfigurationSettingsExample
    {
        /// <summary>Reads settings using the credential in ROUTE4ME_API_KEY.</summary>
        /// <param name="mcs">Optional selector from the caller; null omits it.</param>
        /// <param name="configKey">Optional configuration key from the caller; null omits it.</param>
        /// <param name="error">The SDK error response, if any.</param>
        /// <returns>The original response, including the service's Result string.</returns>
        public static MemberConfigurationSettingsResponse Read(string mcs, string configKey, out ResultResponse error)
        {
            return new MemberConfigurationManagerV5(ApiKey()).GetMemberConfigurationSettings(
                new MemberConfigurationSettingsParameters
                {
                    Mcs = mcs,
                    ConfigKey = configKey
                }, out error);
        }

        /// <summary>Reads settings asynchronously using the credential in ROUTE4ME_API_KEY.</summary>
        /// <param name="mcs">Optional selector from the caller; null omits it.</param>
        /// <param name="configKey">Optional configuration key from the caller; null omits it.</param>
        /// <returns>The original response and SDK error pair.</returns>
        public static Task<Tuple<MemberConfigurationSettingsResponse, ResultResponse>> ReadAsync(string mcs = null, string configKey = null)
        {
            return new MemberConfigurationManagerV5(ApiKey()).GetMemberConfigurationSettingsAsync(
                new MemberConfigurationSettingsParameters
                {
                    Mcs = mcs,
                    ConfigKey = configKey
                });
        }

        private static string ApiKey()
        {
            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey)) throw new InvalidOperationException("Set ROUTE4ME_API_KEY before reading member configuration.");
            return apiKey;
        }
    }
}