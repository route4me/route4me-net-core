using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

namespace Route4Me.BulkBatchingBenchmarks
{
    [MemoryDiagnoser]
    [SimpleJob(RunStrategy.Throughput, launchCount: 2, warmupCount: 3, iterationCount: 8)]
    public class PartitionBenchmark
    {
        [Params(0, 1, 300, 601)]
        public int Count { get; set; }
        [Params(2, 300)]
        public int ChunkSize { get; set; }
        [Params(false, true)]
        public bool Duplicates { get; set; }
        private long[] _ids;

        [GlobalSetup]
        public void Prepare() => _ids = BatchInputs.Create(Count, Duplicates);

        [Benchmark(Baseline = true)]
        public long[][] CorrectedArrayCopyModel() => BatchInputs.ArrayCopies(_ids, ChunkSize);

        [Benchmark]
        public long[][] SinglePassModel() => BatchInputs.SinglePass(_ids, ChunkSize);
    }

    [MemoryDiagnoser]
    [SimpleJob(RunStrategy.Throughput, launchCount: 2, warmupCount: 3, iterationCount: 8)]
    public class PublicBulkBenchmark
    {
        [Params(1, 300, 601)]
        public int Count { get; set; }
        [Params(2, 300)]
        public int ChunkSize { get; set; }
        [Params(false, true)]
        public bool Duplicates { get; set; }
        [Params(ResponsePattern.Accepted, ResponsePattern.Mixed)]
        public ResponsePattern Responses { get; set; }
        private BatchTransport _transport;
        private BulkWorkload _workload;

        [GlobalSetup]
        public void Prepare()
        {
            _transport = new BatchTransport();
            _workload = new BulkWorkload(_transport, Count, ChunkSize, Duplicates, Responses);
        }

        [GlobalCleanup]
        public void Restore() => _transport?.Dispose();

        [Benchmark]
        public int PublicArrayInput() => _workload.Run(materializeOnce: false, verify: false);

        [Benchmark]
        public int MaterializeOnceThenPublicCall() => _workload.Run(materializeOnce: true, verify: false);

        [Benchmark]
        public int PrepartitionedPublicRequests() => _workload.DispatchPrepared(verify: false);
    }
}
