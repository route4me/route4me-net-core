using System;
using System.Linq;

using BenchmarkDotNet.Running;

namespace Route4Me.MemberSnapshotBenchmarks
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            if (args.SequenceEqual(new[] { "--verify" }))
            {
                Verification.Run();
                return 0;
            }
            if (args.Length > 0 && args[0] == "--benchmark")
            {
                var reports = BenchmarkSwitcher.FromTypes(new[]
                {
                    typeof(MemberSnapshotReadsAndWrites), typeof(MemberSnapshotEdits), typeof(SnapshotCopyControls)
                }).Run(args.Skip(1).ToArray()).ToArray();
                return reports.Length == 0 || reports.Any(summary => summary.HasCriticalValidationErrors ||
                    summary.Reports.Any(report => !report.Success)) ? 1 : 0;
            }
            Console.WriteLine("Use --verify for untimed correctness checks. --benchmark requires separately authorized measurements.");
            return args.Length == 0 ? 0 : 2;
        }
    }
}