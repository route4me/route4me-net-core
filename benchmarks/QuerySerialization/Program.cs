using System;
using System.Linq;

using BenchmarkDotNet.Running;

namespace Route4Me.QuerySerializationBenchmarks
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "--verify") return WorkloadVerification.Run();

            if (args.Length >= 2 && args[0] == "--benchmark" && (args[1] == "warm" || args[1] == "cold"))
            {
                var type = args[1] == "warm" ? typeof(WarmQuerySerialization) : typeof(ColdQuerySerialization);
                var summaries = BenchmarkSwitcher.FromTypes(new[] { type }).Run(args.Skip(2).ToArray()).ToArray();
                return summaries.Length == 0 || summaries.Any(summary => summary.HasCriticalValidationErrors ||
                    summary.Reports.Any(report => !report.Success)) ? 1 : 0;
            }

            Console.WriteLine("Use --verify for untimed workload checks. Measurements are opt-in; see README.md.");
            return args.Length == 0 ? 0 : 2;
        }
    }
}