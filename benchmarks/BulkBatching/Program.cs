using System;
using System.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Running;

namespace Route4Me.BulkBatchingBenchmarks
{
    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            if (args.SequenceEqual(new[] { "--verify" }))
            {
                await Verification.Run();
                return 0;
            }
            if (args.Length >= 2 && args[0] == "--benchmark" && (args[1] == "partition" || args[1] == "public"))
            {
                var type = args[1] == "partition" ? typeof(PartitionBenchmark) : typeof(PublicBulkBenchmark);
                var reports = BenchmarkSwitcher.FromTypes(new[] { type }).Run(args.Skip(2).ToArray()).ToArray();
                return reports.Length == 0 || reports.Any(summary => summary.HasCriticalValidationErrors ||
                    summary.Reports.Any(report => !report.Success)) ? 1 : 0;
            }
            Console.WriteLine("Use --verify for untimed equivalence checks. See README.md for opt-in comparisons.");
            return args.Length == 0 ? 0 : 2;
        }
    }
}
