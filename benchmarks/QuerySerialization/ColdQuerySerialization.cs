using System.Globalization;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

namespace Route4Me.QuerySerializationBenchmarks
{
    // MemoryDiagnoser uses an extra iteration, which would no longer be a first serialization.
    [SimpleJob(RunStrategy.ColdStart, launchCount: 5, warmupCount: 0, iterationCount: 1, invocationCount: 1, id: "FirstSerialize")]
    public class ColdQuerySerialization
    {
        private ConsumerParameters _input;
        private CultureInfo _previousCulture;

        [Params(InputSize.Small, InputSize.Typical, InputSize.Large)]
        public InputSize Size { get; set; }

        [Params(ConsumerKind.Basic, ConsumerKind.Tagged, ConsumerKind.Regional)]
        public ConsumerKind Kind { get; set; }

        [Params(true, false)]
        public bool NumericBooleans { get; set; }

        [Params("en-US", "fr-FR")]
        public string CultureName { get; set; }

        [GlobalSetup]
        public void PrepareInput()
        {
            _previousCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(CultureName);
            _input = QueryWorkloads.Create(Size, Kind, NumericBooleans);
            // Do not serialize or perform URL encoding during cold setup.
        }

        [GlobalCleanup]
        public void RestoreCulture()
        {
            CultureInfo.CurrentCulture = _previousCulture;
        }

        [Benchmark(OperationsPerInvoke = 1)]
        public string FirstSerialize()
        {
            return _input.Serialize();
        }
    }
}