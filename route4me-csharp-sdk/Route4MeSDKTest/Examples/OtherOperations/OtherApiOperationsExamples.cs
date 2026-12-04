using System;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.OptimizationProfiles;
using Route4MeSDKLibrary.DataTypes.V5.Orders;
using Route4MeSDKLibrary.DataTypes.V5.Schedules;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Schedules;

namespace Route4MeSDK.Examples
{
    /// <summary>
    /// Focused examples using explicit inputs and the existing synchronous SDK operations.
    /// </summary>
    public static class OtherApiOperationsExamples
    {
        /// <summary>
        /// Requests deletion of the caller-selected existing orders using ROUTE4ME_API_KEY.
        /// </summary>
        /// <param name="orderIds">A nonempty array of existing order IDs.</param>
        /// <param name="error">The SDK's error result, if any.</param>
        /// <returns>The unchanged synchronous StatusResponse; acknowledgment does not verify every order's removal.</returns>
        public static StatusResponse BatchDeleteOrders(string[] orderIds, out ResultResponse error)
        {
            if (orderIds == null || orderIds.Length == 0)
                throw new ArgumentException("Supply existing order IDs.", nameof(orderIds));
            var ids = (string[])orderIds.Clone();
            foreach (string id in ids) RequireText(id, nameof(orderIds));
            var manager = new OrderManagerV5(ApiKey());
            return manager.BatchDelete(new BatchDeleteOrdersRequest { OrderIds = ids }, out error);
        }

        /// <summary>
        /// Requests a master route from an explicitly selected existing route using ROUTE4ME_API_KEY.
        /// </summary>
        /// <param name="routeId">The existing route ID.</param>
        /// <param name="routeName">The caller-selected master route name.</param>
        /// <param name="sync">Whether the server should return creation data synchronously.</param>
        /// <param name="error">The SDK's error result, if any.</param>
        /// <returns>The SDK response, which can acknowledge queued work without returning Data.</returns>
        public static CreateMasterRouteResponse CreateMasterRoute(string routeId, string routeName, bool sync, out ResultResponse error)
        {
            RequireText(routeId, nameof(routeId));
            RequireText(routeName, nameof(routeName));
            var manager = new SchedulesManagerV5(ApiKey());
            return manager.CreateMasterRoute(new CreateMasterRouteRequest
            {
                RouteId = routeId,
                RouteName = routeName,
                Sync = sync
            }, out error);
        }

        /// <summary>
        /// Creates a basic optimization profile with the caller's explicit default choice using ROUTE4ME_API_KEY.
        /// </summary>
        /// <param name="profileName">The new profile name.</param>
        /// <param name="isDefault">Whether the new profile should become the default.</param>
        /// <param name="error">The SDK's error result, if any.</param>
        /// <returns>The SDK's typed profile data, or null when no profile data is returned.</returns>
        public static OptimizationProfile CreateOptimizationProfile(string profileName, bool isDefault, out ResultResponse error)
        {
            RequireText(profileName, nameof(profileName));
            var manager = new OptimizationProfileManagerV5(ApiKey());
            return manager.CreateOptimizationProfile(new OptimizationProfileCreateRequest
            {
                ProfileName = profileName,
                IsDefault = isDefault
            }, out error);
        }

        private static void RequireText(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Supply an explicit value.", parameterName);
        }

        private static string ApiKey()
        {
            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey)) throw new InvalidOperationException("Set ROUTE4ME_API_KEY before running an operation.");
            return apiKey;
        }
    }
}