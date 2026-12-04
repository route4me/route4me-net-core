using System;
using System.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Running;

namespace Route4Me.RouteUpdateBenchmarks
{
    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            if (args.SequenceEqual(new[] { "--verify" }))
            {
                var checks = 0;
                foreach (var size in new[] { 8, 96, 512 })
                foreach (var batch in Enum.GetValues<EditBatch>())
                foreach (var pattern in Enum.GetValues<MatchPattern>())
                {
                    var workload = new RouteWorkload(size, batch, pattern, verifyWire: true);
                    for (var repeat = 0; repeat < 2; repeat++)
                    {
                        workload.Verify(workload.Run());
                        workload.Verify(await workload.RunAsync());
                        checks += 2;
                    }
                }

                Console.WriteLine($"Verified {checks} public route updates and their request sequences.");
                return 0;
            }

            if (args.Length >= 1 && args[0] == "--benchmark")
            {
                var reports = BenchmarkSwitcher.FromTypes(new[] { typeof(RouteUpdateBenchmark) })
                    .Run(args.Skip(1).ToArray()).ToArray();
                return reports.Length == 0 || reports.Any(summary => summary.HasCriticalValidationErrors ||
                    summary.Reports.Any(report => !report.Success)) ? 1 : 0;
            }

            Console.WriteLine("Use --verify for functional checks. See README.md for the measurement entry point.");
            return args.Length == 0 ? 0 : 2;
        }
    }
}