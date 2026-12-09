using System;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>Assigns a caller-selected profile to an existing order group only when invoked.</summary>
    public static class OrderGroupProfileExample
    {
        /// <summary>Returns the complete response text and the SDK error without printing either.</summary>
        public static string Assign(string apiKey, string groupId, string optimizationProfileId,
            out ResultResponse error)
        {
            return new OrderManagerV5(apiKey).AssignOptimizationProfileToOrderGroup(groupId,
                optimizationProfileId, out error);
        }

        /// <summary>Returns the complete response text and error asynchronously without printing either.</summary>
        public static Task<Tuple<string, ResultResponse>> AssignAsync(string apiKey, string groupId,
            string optimizationProfileId, CancellationToken cancellationToken = default)
        {
            return new OrderManagerV5(apiKey).AssignOptimizationProfileToOrderGroupAsync(groupId,
                optimizationProfileId, cancellationToken);
        }
    }
}