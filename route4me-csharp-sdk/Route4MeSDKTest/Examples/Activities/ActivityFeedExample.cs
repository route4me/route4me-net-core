using System;
using System.Globalization;

using Route4MeSDK.QueryTypes;

namespace Route4MeSDK.Examples
{
    public static class ActivityFeedExample
    {
        public static int Run(string[] args)
        {
            const string usage = "activity-feed [limit] [offset]\nReads GET /api.v4/activity_feed.php. Limit defaults to 10; offset defaults to 0.\nSet ROUTE4ME_API_KEY in the environment before requesting data.";
            if (args.Length == 2 && args[1] == "--help")
            {
                Console.WriteLine(usage);
                return 0;
            }

            var limit = 10;
            var offset = 0;
            if (args.Length < 1 || args.Length > 3 || args[0] != "activity-feed" ||
                (args.Length > 1 && (!int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out limit) || limit < 1)) ||
                (args.Length > 2 && (!int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out offset) || offset < 0)))
            {
                Console.Error.WriteLine(usage);
                return 2;
            }

            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before requesting the activity feed.");
                return 2;
            }

            var manager = new Route4MeManager(apiKey);
            var activities = manager.GetActivityFeed(new ActivityParameters { Limit = limit, Offset = offset }, out var error);
            if (!string.IsNullOrEmpty(error) || activities == null)
            {
                Console.Error.WriteLine("The activity feed request failed.");
                return 1;
            }

            Console.WriteLine($"Received {activities.Length} activities.");
            foreach (var activity in activities)
                Console.WriteLine($"{activity.ActivityId}: {activity.ActivityMessage}");
            return 0;
        }
    }
}