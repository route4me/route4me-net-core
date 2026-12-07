using BenchmarkDotNet.Running;

namespace Route4Me.AddressSearchBenchmarks;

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
            var summaries = BenchmarkSwitcher.FromTypes(new[] { typeof(AddressSearchBenchmarks) })
                .Run(args.Skip(1).ToArray()).ToArray();
            return summaries.Length == 0 || summaries.Any(s => s.HasCriticalValidationErrors ||
                s.Reports.Any(report => !report.Success)) ? 1 : 0;
        }

        if (args.Length == 2 && args[0] == "--retention" && (args[1] == "repeated" || args[1] == "distinct"))
        {
            RetentionProbe.Run(args[1] == "distinct");
            return 0;
        }

        Console.WriteLine("Use --verify, --benchmark, or --retention repeated|distinct.");
        return args.Length == 0 ? 0 : 2;
    }
}
