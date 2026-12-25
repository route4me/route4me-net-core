using System;
using System.Globalization;
using System.Linq;

using Route4MeSDKLibrary.DataTypes.V5.RouteStatus;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>
    /// Runs one explicitly selected route status change using caller-supplied data.
    /// </summary>
    public static class RouteStatusExample
    {
        /// <summary>
        /// Uses ROUTE4ME_API_KEY and the existing synchronous SDK methods.
        /// </summary>
        /// <param name="args">Command, operation, route IDs, and update values when required.</param>
        /// <returns>Zero for a usable response, one for request failure, or two for invalid input.</returns>
        public static int Run(string[] args)
        {
            if (args?.Length == 2 && args[0] == "route-status" && args[1] == "--help")
            {
                PrintUsage();
                return 0;
            }

            if (args == null || args.Length < 3 || args[0] != "route-status" ||
                (args[1] != "rollback" && args[1] != "update" && args[1] != "planned") ||
                (args[1] == "rollback" && args.Length != 3) ||
                (args[1] == "update" && args.Length != 7))
            {
                PrintUsage();
                return 2;
            }

            var routeIds = args[1] == "planned" ? args.Skip(2).ToArray() : new[] { args[2] };
            if (routeIds.Any(id => !IsUsableId(id, args[1] != "planned")))
            {
                PrintUsage();
                return 2;
            }

            RouteStatusRequest request = null;
            if (args[1] == "update" && !TryReadUpdate(args, out request))
            {
                PrintUsage();
                return 2;
            }

            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before changing route status.");
                return 2;
            }

            try
            {
                var manager = new RouteStatusManagerV5(apiKey);
                if (args[1] == "planned")
                {
                    var response = manager.UpdateRouteStatusAsPlanned(
                        new UpdateRouteStatusAsPlannedParameters { RouteIds = routeIds }, out var error);
                    if (error != null || response?.Data == null || response.Data.Length == 0 ||
                        response.Data.Any(item => item == null || !HasStatus(item.RouteId, item.Status)))
                        return RequestFailed();

                    Console.WriteLine($"Returned route statuses: {response.Data.Length}");
                    foreach (var item in response.Data)
                        PrintStatus(item.RouteId, item.Status, item.Latitude, item.Longitude,
                            item.PlannedAt, item.StartedAt, item.PausedAt, item.CompletedAt);
                    return 0;
                }

                // The SDK places this argument directly into the path; encode the caller's raw ID once.
                string routeId = Uri.EscapeDataString(routeIds[0]);
                Route4MeSDK.DataTypes.V5.ResultResponse resultResponse;
                var status = args[1] == "rollback"
                    ? manager.RollbackRouteStatus(routeId, out resultResponse)
                    : manager.UpdateRouteStatus(routeId, request, out resultResponse);
                if (resultResponse != null || status == null || !HasStatus(status.RouteId, status.Status))
                    return RequestFailed();

                PrintStatus(status.RouteId, status.Status, status.Latitude, status.Longitude,
                    status.PlannedAt, status.StartedAt, status.PausedAt, status.CompletedAt);
                return 0;
            }
            catch (Exception)
            {
                return RequestFailed();
            }
        }

        private static bool IsUsableId(string id, bool inPath)
        {
            if (string.IsNullOrWhiteSpace(id) || id.StartsWith("--", StringComparison.Ordinal)) return false;
            return !inPath || !id.Split('/', '\\').Any(segment => segment == "." || segment == "..");
        }

        private static bool TryReadUpdate(string[] args, out RouteStatusRequest request)
        {
            request = null;
            if (args[3] != "planned" && args[3] != "started" && args[3] != "paused" && args[3] != "completed")
                return false;
            if (!double.TryParse(args[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude) ||
                double.IsNaN(latitude) || latitude < -90 || latitude > 90 ||
                !double.TryParse(args[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude) ||
                double.IsNaN(longitude) || longitude < -180 || longitude > 180 ||
                !long.TryParse(args[6], NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp))
                return false;

            request = new RouteStatusRequest
            {
                Status = args[3],
                Latitude = latitude,
                Longitude = longitude,
                EventTimestamp = timestamp
            };
            return true;
        }

        private static bool HasStatus(string routeId, string status)
        {
            return !string.IsNullOrWhiteSpace(routeId) && !string.IsNullOrWhiteSpace(status);
        }

        private static void PrintStatus(string routeId, string status, double? latitude, double? longitude,
            long? plannedAt, long? startedAt, long? pausedAt, long? completedAt)
        {
            Console.WriteLine($"Route ID: {routeId}");
            Console.WriteLine($"Status: {status}");
            Console.WriteLine($"Latitude: {latitude?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}");
            Console.WriteLine($"Longitude: {longitude?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}");
            Console.WriteLine($"Planned at (Unix seconds): {plannedAt?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}");
            Console.WriteLine($"Started at (Unix seconds): {startedAt?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}");
            Console.WriteLine($"Paused at (Unix seconds): {pausedAt?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}");
            Console.WriteLine($"Completed at (Unix seconds): {completedAt?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}");
        }

        private static int RequestFailed()
        {
            Console.Error.WriteLine("Unable to complete the route status operation.");
            return 1;
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine("Usage: route-status rollback <existing-route-id>");
            Console.Error.WriteLine("       route-status update <existing-route-id> <planned|started|paused|completed> <latitude> <longitude> <event-unix-seconds>");
            Console.Error.WriteLine("       route-status planned <existing-route-id> [<existing-route-id> ...]");
            Console.Error.WriteLine("All three commands change route state, including rollback's GET request. Supply raw IDs, not URL-encoded IDs.");
            Console.Error.WriteLine("Coordinates use a decimal point; event time is nonnegative Unix seconds. The service decides which transitions and rollbacks are allowed.");
        }
    }
}