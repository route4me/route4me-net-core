using System;
using System.Text.RegularExpressions;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    public static class VehicleJobExample
    {
        public static int Run(string[] args)
        {
            const string usage = "vehicle-job <job-id>\nReads the V5 /vehicles/job-tracker/status/{job-id} endpoint.\nUse an existing job ID containing letters, digits, hyphens or underscores.\nSet ROUTE4ME_API_KEY in the environment before requesting data.";
            if (args.Length == 2 && args[1] == "--help")
            {
                Console.WriteLine(usage);
                return 0;
            }
            if (args.Length != 2 || args[0] != "vehicle-job" || !Regex.IsMatch(args[1], "^[A-Za-z0-9_-]+$"))
            {
                Console.Error.WriteLine(usage);
                return 2;
            }

            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before requesting vehicle job status.");
                return 2;
            }

            var manager = new VehicleManagerV5(apiKey);
            var status = manager.GetVehicleJobStatus(args[1], out var error);
            if (error != null || status == null)
            {
                Console.Error.WriteLine("The vehicle job status request failed.");
                return 1;
            }
            Console.WriteLine($"Job {args[1]}: status={status.Status}");
            return 0;
        }
    }
}