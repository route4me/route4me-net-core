using System;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.Schedules;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>
    /// Lists schedules with the existing synchronous or asynchronous SDK method.
    /// </summary>
    public static class SchedulesListExample
    {
        /// <summary>
        /// Runs the opt-in schedules list command using ROUTE4ME_API_KEY.
        /// </summary>
        /// <param name="args">Command name, list operation, and optional trailing --async.</param>
        /// <returns>Zero on success, one on request failure, or two for invalid input or missing credentials.</returns>
        public static int Run(string[] args)
        {
            return RunAsync(args).GetAwaiter().GetResult();
        }

        private static async Task<int> RunAsync(string[] args)
        {
            if (args?.Length == 2 && args[0] == "schedules" && args[1] == "--help")
            {
                PrintUsage();
                return 0;
            }
            if (args == null || args.Length < 2 || args.Length > 3 || args[0] != "schedules" ||
                args[1] != "list" || (args.Length == 3 && args[2] != "--async"))
            {
                PrintUsage();
                return 2;
            }

            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before listing schedules.");
                return 2;
            }

            try
            {
                var manager = new SchedulesManagerV5(apiKey);
                ScheduleList response;
                ResultResponse error;
                if (args.Length == 3)
                {
                    var result = await manager.GetSchedulesListAsync().ConfigureAwait(false);
                    response = result.Item1;
                    error = result.Item2;
                }
                else
                {
                    response = manager.GetSchedulesList(out error);
                }
                if (error != null || response?.Data == null) return RequestFailed();

                Console.WriteLine($"Received {response.Data.Length} schedules.");
                foreach (var schedule in response.Data)
                {
                    if (schedule == null) continue;
                    Console.WriteLine($"Schedule {schedule.ScheduleUid ?? "(unknown)"}: {schedule.Name ?? "(unnamed)"}");
                }
                return 0;
            }
            catch (Exception)
            {
                return RequestFailed();
            }
        }

        private static int RequestFailed()
        {
            Console.Error.WriteLine("Unable to list schedules.");
            return 1;
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine("Usage: schedules list [--async]");
            Console.Error.WriteLine("Reads the schedule collection without creating, changing, or deleting schedules or routes.");
        }
    }
}