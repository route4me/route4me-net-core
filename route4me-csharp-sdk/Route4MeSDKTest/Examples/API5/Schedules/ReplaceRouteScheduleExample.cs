using System;
using System.Globalization;
using System.Linq;

using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Schedules;

namespace Route4MeSDK.Examples
{
    public static class ReplaceRouteScheduleExample
    {
        public static int Run(string[] args)
        {
            const string usage = "Usage: replace-route-schedule --replace <raw-route-id> <schedule-uid> <member-id> <vehicle-id>";
            if (args?.Length == 2 && args[0] == "replace-route-schedule" && args[1] == "--help")
            {
                Console.WriteLine(usage);
                return 0;
            }
            if (args == null || args.Length != 6 || args[0] != "replace-route-schedule" || args[1] != "--replace" ||
                InvalidIdentifier(args[2]) || args[2] == "." || args[2] == ".." ||
                InvalidIdentifier(args[3]) || InvalidIdentifier(args[5]) ||
                !long.TryParse(args[4], NumberStyles.None, CultureInfo.InvariantCulture, out var memberId) || memberId <= 0)
            {
                Console.Error.WriteLine(usage);
                return 2;
            }
            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before replacing a route schedule.");
                return 2;
            }
            try
            {
                var request = new ReplaceRouteScheduleBodyRequest
                {
                    ScheduleUid = args[3],
                    MemberId = memberId,
                    VehicleId = args[5]
                };
                var response = new SchedulesManagerV5(apiKey).ReplaceRouteSchedule(Uri.EscapeDataString(args[2]), request, out var error);
                if (error != null || response?.Data == null || response.Data.Length == 0 || response.Data.Any(item => item == null))
                    return Failure();
                Console.WriteLine("Route-schedule records returned: " + response.Data.Length);
                return 0;
            }
            catch (Exception)
            {
                return Failure();
            }
        }

        private static bool InvalidIdentifier(string value)
        {
            return string.IsNullOrWhiteSpace(value) || value.StartsWith("--", StringComparison.Ordinal) || value.Any(char.IsControl);
        }

        private static int Failure()
        {
            Console.Error.WriteLine("No usable replacement result was returned. Check the route schedule before retrying; the request may have taken effect.");
            return 1;
        }
    }
}