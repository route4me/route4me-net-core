using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>Reads existing OA routes and returns counts without printing route or account data.</summary>
    public static class RouteDataExample
    {
        /// <summary>Returns the actual address count, or null when no address array is returned.</summary>
        public static int? ActualAddressCount(OperationalAssessmentRouteDataManager manager, string analyzedRouteId)
        {
            return AddressCount(manager.GetActualRouteData(analyzedRouteId));
        }

        /// <summary>Returns the actual address count, or null when no address array is returned.</summary>
        public static async Task<int?> ActualAddressCountAsync(OperationalAssessmentRouteDataManager manager, string analyzedRouteId)
        {
            return AddressCount(await manager.GetActualRouteDataAsync(analyzedRouteId).ConfigureAwait(false));
        }

        /// <summary>Returns the combined route-scenario count, or null when no scenario object is returned.</summary>
        public static int? CombinedScenarioCount(OperationalAssessmentRouteDataManager manager, string analyzedRouteId)
        {
            return ScenarioCount(manager.GetCombinedRouteData(analyzedRouteId));
        }

        /// <summary>Returns the combined route-scenario count, or null when no scenario object is returned.</summary>
        public static async Task<int?> CombinedScenarioCountAsync(OperationalAssessmentRouteDataManager manager, string analyzedRouteId)
        {
            return ScenarioCount(await manager.GetCombinedRouteDataAsync(analyzedRouteId).ConfigureAwait(false));
        }

        /// <summary>Returns the optimized address count, or null when no address array is returned.</summary>
        public static int? OptimizedAddressCount(OperationalAssessmentRouteDataManager manager, string routeId)
        {
            return AddressCount(manager.GetRouteData(routeId));
        }

        /// <summary>Returns the optimized address count, or null when no address array is returned.</summary>
        public static async Task<int?> OptimizedAddressCountAsync(OperationalAssessmentRouteDataManager manager, string routeId)
        {
            return AddressCount(await manager.GetRouteDataAsync(routeId).ConfigureAwait(false));
        }

        private static int? AddressCount(JObject document)
        {
            return (document["addresses"] as JArray)?.Count;
        }

        private static int? ScenarioCount(JObject document)
        {
            return ((document["data"] as JObject)?["routes"] as JObject)?.Count;
        }
    }
}