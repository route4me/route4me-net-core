using System;
using System.Linq;
using System.Web;

using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Schedules;

namespace Route4MeSDK.Examples
{
    public static class DeleteScheduleExample
    {
        public static int Run(string[] args)
        {
            if (args?.Length == 2 && args[0] == "delete-schedule" && args[1] == "--help")
            {
                Console.WriteLine("delete-schedule --delete <raw-schedule-uid> --keep-routes|--delete-associated-routes");
                Console.WriteLine("Deletes an existing schedule. Choose explicitly whether associated routes are also deleted.");
                return 0;
            }

            if (args == null || args.Length != 4 || args[0] != "delete-schedule" || args[1] != "--delete"
                || !ValidId(args[2]) || (args[3] != "--keep-routes" && args[3] != "--delete-associated-routes"))
            {
                Console.Error.WriteLine("Use delete-schedule --help. An existing schedule UID and an explicit cleanup choice are required.");
                return 2;
            }

            var withRoutes = args[3] == "--delete-associated-routes";
            var parameters = new DeleteScheduleParameters
            {
                ScheduleUid = Uri.EscapeDataString(args[2]),
                WithRoutes = withRoutes
            };
            var cleanupValues = HttpUtility.ParseQueryString(parameters.Serialize()).GetValues("with-routes");
            if (cleanupValues == null || cleanupValues.Length != 1 || cleanupValues[0] != (withRoutes ? "1" : "0"))
            {
                Console.Error.WriteLine("This SDK cannot send the documented cleanup choice. Update the schedule deletion query support before deleting.");
                return 2;
            }

            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before deleting a schedule.");
                return 2;
            }

            try
            {
                var response = new SchedulesManagerV5(apiKey).DeleteSchedule(parameters, out var error);
                if (error != null || response?.Data == null || response.Data.Any(schedule => schedule == null))
                    return Unconfirmed();

                Console.WriteLine("Schedule response records: " + response.Data.Length);
                return 0;
            }
            catch (Exception)
            {
                return Unconfirmed();
            }
        }

        private static bool ValidId(string value)
        {
            return !string.IsNullOrWhiteSpace(value) && value != "." && value != ".."
                && !value.StartsWith("--", StringComparison.Ordinal) && !value.Contains("://")
                && !value.Any(char.IsControl);
        }

        private static int Unconfirmed()
        {
            Console.Error.WriteLine("Deletion outcome could not be confirmed. Check the schedule before retrying.");
            return 1;
        }
    }
}