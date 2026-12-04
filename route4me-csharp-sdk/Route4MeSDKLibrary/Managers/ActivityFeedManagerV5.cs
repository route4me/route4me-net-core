using System;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.Activities;
using Route4MeSDKLibrary.QueryTypes.V5.Activities;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads the account activity feed.</summary>
    public class ActivityFeedManagerV5 : Route4MeManagerBase
    {
        /// <summary>Creates an activity-feed manager.</summary>
        /// <param name="apiKey">The account API key.</param>
        public ActivityFeedManagerV5(string apiKey) : base(apiKey) { }

        /// <summary>Creates an activity-feed manager with a logger.</summary>
        /// <param name="apiKey">The account API key.</param>
        /// <param name="logger">The SDK logger.</param>
        public ActivityFeedManagerV5(string apiKey, ILogger logger) : base(apiKey, logger) { }

        /// <summary>Reads one page of account activities.</summary>
        /// <param name="query">Optional filters and pagination, or null for service defaults.</param>
        /// <param name="resultResponse">The SDK error when the request fails.</param>
        /// <returns>The activity page, or null when no response is available.</returns>
        public ActivityFeedPage GetActivities(ActivityFeedQuery query, out ResultResponse resultResponse)
        {
            return GetJsonObjectFromAPI<ActivityFeedPage>(ActivityFeedQuery.ToParameters(query),
                R4MEInfrastructureSettingsV5.ActivityFeed, HttpMethodType.Get, out resultResponse);
        }

        /// <summary>Reads one page of account activities asynchronously.</summary>
        /// <param name="query">Optional filters and pagination, or null for service defaults.</param>
        /// <returns>The activity page and SDK error, if any.</returns>
        public Task<Tuple<ActivityFeedPage, ResultResponse>> GetActivitiesAsync(ActivityFeedQuery query = null)
        {
            return GetJsonObjectFromAPIAsync<ActivityFeedPage>(ActivityFeedQuery.ToParameters(query),
                R4MEInfrastructureSettingsV5.ActivityFeed, HttpMethodType.Get);
        }
    }
}