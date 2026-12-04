using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.Schedules;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Schedules;

namespace Route4MeSDK.Examples
{
    /// <summary>Reads a schedule preview for an existing route without printing its identifiers or dates.</summary>
    public static class SchedulePreviewExample
    {
        public static int Run(string[] args)
        {
            return RunAsync(args).GetAwaiter().GetResult();
        }

        private static async Task<int> RunAsync(string[] args)
        {
            const string usage = "schedule-preview <raw-route-id> <start YYYY-MM-DD> <end YYYY-MM-DD> [--async]\nSet ROUTE4ME_API_KEY in the environment. Reads one preview; does not create or change a schedule.";
            if (args != null && args.Length == 2 && args[0] == "schedule-preview" && args[1] == "--help")
            {
                Console.WriteLine(usage);
                return 0;
            }

            if (args == null || (args.Length != 4 && args.Length != 5) || args[0] != "schedule-preview" ||
                string.IsNullOrWhiteSpace(args[1]) || args[1].StartsWith("--", StringComparison.Ordinal) ||
                args[1] == "." || args[1] == ".." || (args.Length == 5 && args[4] != "--async") ||
                !DateTime.TryParseExact(args[2], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) ||
                !DateTime.TryParseExact(args[3], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end) || start > end)
            {
                Console.Error.WriteLine(usage);
                return 2;
            }

            var key = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(key))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before requesting a schedule preview.");
                return 2;
            }

            try
            {
                var manager = new SchedulesManagerV5(key);
                var parameters = new RouteSchedulePreviewParameters { Start = args[2], End = args[3] };
                string routeId = Uri.EscapeDataString(args[1]);
                RouteSchedulePreview preview;
                ResultResponse error;
                if (args.Length == 5)
                {
                    var response = await manager.GetRouteSchedulePreviewAsync(routeId, parameters).ConfigureAwait(false);
                    preview = response.Item1;
                    error = response.Item2;
                }
                else preview = manager.GetRouteSchedulePreview(routeId, parameters, out error);

                if (error != null || preview?.Dates == null || preview.Dates.Any(item => item == null))
                    return Failed();

                Console.WriteLine($"Preview entries: {preview.Dates.Length}");
                Console.WriteLine($"Scheduled entries: {preview.Dates.Count(item => item.Scheduled)}");
                Console.WriteLine($"Created entries: {preview.Dates.Count(item => item.Created)}");
                Console.WriteLine($"Excluded entries: {preview.Dates.Count(item => item.Excluded)}");
                return 0;
            }
            catch (Exception)
            {
                return Failed();
            }
        }

        private static int Failed()
        {
            Console.Error.WriteLine("The schedule preview could not be read.");
            return 1;
        }
    }
}