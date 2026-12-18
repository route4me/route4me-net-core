using System;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.Orders;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>
    /// Reads top-level V5 custom order fields without printing field names or values.
    /// </summary>
    public static class OrderCustomUserFieldsExample
    {
        /// <summary>Reads field definitions using ROUTE4ME_API_KEY from the process environment.</summary>
        /// <param name="error">The SDK error result, if any.</param>
        /// <returns>The unchanged typed response envelope.</returns>
        public static OrderCustomUserFieldsResponse Read(out ResultResponse error)
        {
            return new OrderManagerV5(ApiKey()).GetOrderCustomUserFields(out error);
        }

        /// <summary>Reads field definitions asynchronously using ROUTE4ME_API_KEY.</summary>
        /// <returns>The unchanged response and error pair from the SDK.</returns>
        public static Task<Tuple<OrderCustomUserFieldsResponse, ResultResponse>> ReadAsync()
        {
            return new OrderManagerV5(ApiKey()).GetOrderCustomUserFieldsAsync();
        }

        private static string ApiKey()
        {
            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey)) throw new InvalidOperationException("Set ROUTE4ME_API_KEY before reading custom order fields.");
            return apiKey;
        }
    }
}