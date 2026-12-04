using System.Collections.Generic;
using System.Globalization;
using System.IO;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

using Route4MeSDK.FastProcessing;

namespace Route4Me.CsvDispatchBenchmarks
{
    [MemoryDiagnoser]
    [SimpleJob(RunStrategy.Throughput, launchCount: 2, warmupCount: 3, iterationCount: 8)]
    public class ContactCsvBenchmark
    {
        [Params(1, 2048)] public int RowCount { get; set; }
        [Params(false, true)] public bool Wide { get; set; }
        [Params(false, true)] public bool InvalidColor { get; set; }

        private CsvInput input;
        private Dictionary<string, string> savedMapping;
        private CultureInfo savedCulture;

        [GlobalSetup]
        public void Prepare()
        {
            savedCulture = CultureInfo.CurrentCulture;
            savedMapping = FastFileReading.csvAddressMapping;
            input = new CsvInput(RowCount, Wide, InvalidColor);
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            FastFileReading.csvAddressMapping = input.Mapping;
        }

        [GlobalCleanup]
        public void Cleanup()
        {
            FastFileReading.csvAddressMapping = savedMapping;
            CultureInfo.CurrentCulture = savedCulture;
            input?.Dispose();
        }

        [Benchmark] public int ReadPublicFile() => input.Read();
        [Benchmark] public void ValidatePublicFileQuietly() => input.Validate(false, TextWriter.Null);
        [Benchmark] public void ValidatePublicFileWithDiagnostics() => input.Validate(true, TextWriter.Null);
    }

    [MemoryDiagnoser]
    [SimpleJob(RunStrategy.Throughput, launchCount: 2, warmupCount: 3, iterationCount: 8)]
    public class ColumnLookupBenchmark
    {
        [Params(1, 2048)] public int RowCount { get; set; }
        [Params(false, true)] public bool Wide { get; set; }
        private CsvInput input;

        [GlobalSetup] public void Prepare() => input = new CsvInput(RowCount, Wide, false);
        [GlobalCleanup] public void Cleanup() => input?.Dispose();
        [Benchmark(Baseline = true)] public long ResolvePerCell() => ColumnLookup.PerCell(input);
        [Benchmark] public long ResolveOncePerFile() => ColumnLookup.PerFile(input);
    }
}
