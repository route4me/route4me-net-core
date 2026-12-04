using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

using Route4MeSDK.DataTypes;

namespace Route4Me.RouteUpdateBenchmarks
{
    public enum EditBatch { Single, Quarter }
    public enum MatchPattern { ById, Missing, Fallback, IdBeforeText, DuplicateId, RepeatedText, NullId, NullText, CaseMismatch }

    [MemoryDiagnoser]
    [SimpleJob(RunStrategy.Throughput, launchCount: 2, warmupCount: 3, iterationCount: 8)]
    public class RouteUpdateBenchmark
    {
        [Params(8, 96, 512)]
        public int Stops { get; set; }

        [Params(EditBatch.Single, EditBatch.Quarter)]
        public EditBatch Batch { get; set; }

        [ParamsAllValues]
        public MatchPattern Pattern { get; set; }

        private RouteWorkload _workload;

        [GlobalSetup]
        public void Prepare()
        {
            _workload = new RouteWorkload(Stops, Batch, Pattern, verifyWire: false);
        }

        [Benchmark]
        public DataObjectRoute Update() => _workload.Run();

        [Benchmark]
        public Task<DataObjectRoute> UpdateAsync() => _workload.RunAsync();
    }
}