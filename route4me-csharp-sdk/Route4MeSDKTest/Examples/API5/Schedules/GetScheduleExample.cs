using System;
using System.Linq;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.Schedules;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    public static class GetScheduleExample
    {
        public static int Run(string[] args)
        {
            const string usage = "Usage: get-schedule <raw-schedule-uid> [--async]";
            if (args?.Length == 2 && args[0] == "get-schedule" && args[1] == "--help")
            {
                Console.WriteLine(usage);
                return 0;
            }
            if (args == null || (args.Length != 2 && args.Length != 3) || args[0] != "get-schedule" ||
                string.IsNullOrWhiteSpace(args[1]) || args[1].StartsWith("--", StringComparison.Ordinal) ||
                args[1] == "." || args[1] == ".." || args[1].Any(char.IsControl) ||
                (args.Length == 3 && args[2] != "--async"))
            {
                Console.Error.WriteLine(usage);
                return 2;
            }
            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before reading a schedule.");
                return 2;
            }
            try
            {
                var manager = new SchedulesManagerV5(apiKey);
                var encodedUid = Uri.EscapeDataString(args[1]);
                ScheduleList response;
                ResultResponse error;
                if (args.Length == 3)
                {
                    var result = manager.GetScheduleAsync(encodedUid).GetAwaiter().GetResult();
                    response = result.Item1;
                    error = result.Item2;
                }
                else response = manager.GetSchedule(encodedUid, out error);
                if (error != null || response?.Data == null || response.Data.Any(item => item == null))
                    return Failure();
                Console.WriteLine("Schedules returned: " + response.Data.Length);
                Console.WriteLine("Schedules with JSON text: " + response.Data.Count(item => item.ScheduleJson != null));
                Console.WriteLine("Schedules with legacy arrays: " + response.Data.Count(item => item.ScheduleData != null));
                return 0;
            }
            catch (Exception)
            {
                return Failure();
            }
        }

        private static int Failure()
        {
            Console.Error.WriteLine("The schedule could not be read.");
            return 1;
        }
    }
}