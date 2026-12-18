using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

namespace Route4Me.JsonChunkBenchmarks
{
    [MemoryDiagnoser]
    [SimpleJob(RunStrategy.Throughput, launchCount: 2, warmupCount: 3, iterationCount: 8)]
    public class JsonChunkBenchmark
    {
        [Params(17, 601)]
        public int Rows { get; set; }

        [Params(32, 1024)]
        public int AddressPadding { get; set; }

        [Params(1, 16, 300)]
        public int ChunkSize { get; set; }

        [Params(false, true)]
        public bool RetainPayloads { get; set; }

        private ChunkWorkload _workload;

        [GlobalSetup]
        public void Prepare()
        {
            _workload = ChunkWorkload.Create(Rows, AddressPadding, ChunkSize, RetainPayloads, verify: false);
        }

        [GlobalCleanup]
        public void Cleanup() => _workload?.Dispose();

        [Benchmark]
        public long ReadChunks() => _workload.Run();

        [Benchmark]
        public Task<long> ReadChunksAsync() => _workload.RunAsync();
    }
}
