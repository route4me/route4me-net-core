using System;
using System.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Running;

namespace Route4Me.JsonChunkBenchmarks
{
    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            if (args.SequenceEqual(new[] { "--verify" }))
            {
                await ReaderVerification.Run();
                return 0;
            }

            if (args.Length >= 1 && args[0] == "--benchmark")
            {
                var reports = BenchmarkSwitcher.FromTypes(new[] { typeof(JsonChunkBenchmark) })
                    .Run(args.Skip(1).ToArray()).ToArray();
                return reports.Length == 0 || reports.Any(summary => summary.HasCriticalValidationErrors ||
                    summary.Reports.Any(report => !report.Success)) ? 1 : 0;
            }

            Console.WriteLine("Use --verify for untimed workload checks. Measurements are opt-in; see README.md.");
            return args.Length == 0 ? 0 : 2;
        }
    }
}
