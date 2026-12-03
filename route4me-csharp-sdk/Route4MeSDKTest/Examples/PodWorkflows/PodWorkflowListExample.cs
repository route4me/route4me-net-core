using System;
using System.Globalization;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.PodWorkflows;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.PodWorkflows;

namespace Route4MeSDK.Examples
{
    /// <summary>
    /// Lists one page of POD workflows without creating or changing workflows.
    /// </summary>
    public static class PodWorkflowListExample
    {
        /// <summary>
        /// Runs the opt-in pod-workflows command using ROUTE4ME_API_KEY.
        /// </summary>
        /// <param name="args">Command name, optional page size and cursor, and optional trailing --async.</param>
        /// <returns>Zero on success, one on request failure, or two for invalid input or missing credentials.</returns>
        public static int Run(string[] args)
        {
            return RunAsync(args).GetAwaiter().GetResult();
        }

        private static async Task<int> RunAsync(string[] args)
        {
            if (args.Length == 2 && args[0] == "pod-workflows" && args[1] == "--help")
            {
                PrintUsage();
                return 0;
            }

            bool useAsync = args.Length > 1 && args[args.Length - 1] == "--async";
            int argumentCount = args.Length - (useAsync ? 1 : 0);
            int perPage = 25;
            if (argumentCount < 1 || argumentCount > 3 || args[0] != "pod-workflows" ||
                (argumentCount > 1 && (!int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out perPage) || perPage < 1)) ||
                (argumentCount > 2 && string.IsNullOrWhiteSpace(args[2])))
            {
                PrintUsage();
                return 2;
            }

            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before listing POD workflows.");
                return 2;
            }

            var parameters = new PodWorkflowListParameters
            {
                PerPage = perPage,
                Cursor = argumentCount > 2 ? args[2] : null
            };
            var manager = new PodWorkflowManagerV5(apiKey);
            PodWorkflowsResponse response;
            ResultResponse error;
            if (useAsync)
            {
                var result = await manager.GetPodWorkflowsAsync(parameters).ConfigureAwait(false);
                response = result.Item1;
                error = result.Item2;
            }
            else
            {
                response = manager.GetPodWorkflows(parameters, out error);
            }

            if (response?.Data == null || error?.Status == false)
            {
                Console.Error.WriteLine("Unable to list POD workflows.");
                return 1;
            }

            Console.WriteLine($"Received {response.Data.Length} workflows (total: {response.TotalItemsCount}).");
            foreach (var workflow in response.Data)
            {
                if (workflow != null) Console.WriteLine($"{workflow.WorkflowGuid}: {workflow.Title}");
            }
            if (!string.IsNullOrEmpty(response.NextPageCursor))
                Console.WriteLine($"Next page cursor: {response.NextPageCursor}");
            return 0;
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine("Usage: pod-workflows [per-page] [cursor] [--async]");
            Console.Error.WriteLine("Lists one page from /modules/api/v5.0/workflows (default page size: 25).");
        }
    }
}