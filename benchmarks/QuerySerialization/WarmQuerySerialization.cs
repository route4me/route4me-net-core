using System.Globalization;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

namespace Route4Me.QuerySerializationBenchmarks
{
    [MemoryDiagnoser]
    [SimpleJob(RunStrategy.Throughput, launchCount: 2, warmupCount: 3, iterationCount: 8, id: "Warm")]
    public class WarmQuerySerialization
    {
        private ConsumerParameters[] _inputs;
        private CultureInfo _previousCulture;

        [Params(InputSize.Small, InputSize.Typical, InputSize.Large)]
        public InputSize Size { get; set; }

        [Params(TypePattern.Repeated, TypePattern.Mixed)]
        public TypePattern Pattern { get; set; }

        [Params(true, false)]
        public bool NumericBooleans { get; set; }

        [Params("en-US", "fr-FR")]
        public string CultureName { get; set; }

        [GlobalSetup]
        public void PrepareInputs()
        {
            _previousCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(CultureName);
            _inputs = QueryWorkloads.CreateBatch(Size, Pattern, NumericBooleans);
            // Warm each runtime type and input; construction is outside the measured operation.
            QueryWorkloads.SerializeBatch(_inputs);
        }

        [GlobalCleanup]
        public void RestoreCulture()
        {
            CultureInfo.CurrentCulture = _previousCulture;
        }

        [Benchmark(OperationsPerInvoke = QueryWorkloads.OperationsPerBatch)]
        public int SerializeBatch()
        {
            return QueryWorkloads.SerializeBatch(_inputs);
        }
    }
}