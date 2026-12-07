using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;

namespace Route4Me.AddressSearchBenchmarks;

internal static class RetentionProbe
{
    // Call each series in a separate process and keep only the SDK's own surviving state
    // across samples. Forced collections belong exclusively to the opt-in retention probe.
    internal static void Run(bool distinct)
    {
        Exercise(false, 0, 32);
        long baseline = GC.GetTotalMemory(forceFullCollection: true);
        string mode = distinct ? "distinct" : "repeated";
        Console.WriteLine($"Mode {mode}, baseline live bytes {baseline}");
        int offset = 0;
        foreach (int total in new[] { 100, 1000, 5000 })
        {
            Exercise(distinct, offset, total - offset);
            long live = GC.GetTotalMemory(forceFullCollection: true);
            Console.WriteLine($"Calls {total}, managed live bytes {live}, delta from baseline {live - baseline}");
            offset = total;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Exercise(bool distinct, int offset, int count)
    {
        var transport = SearchTransport.Instance;
        for (int i = offset; i < offset + count; i++)
        {
            string extension = distinct ? $"extension_{i}" : "extension_fixed";
            var rows = new JArray { new JArray(42, "value") };
            var input = new SearchInput(new[] { "address_id", extension }, rows);
            var raw = transport.Search(input, out var contacts, out string error);
            if (raw?.Total != 1 || raw.Fields[1] != extension || contacts.Single().AddressId != 42 ||
                error != "Some of the properties have the wrong name")
                throw new InvalidOperationException("Unexpected retained-memory workload result.");
        }
        transport.ReleaseFixture();
    }
}
