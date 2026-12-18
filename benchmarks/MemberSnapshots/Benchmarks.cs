using System.Collections.Generic;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;

namespace Route4Me.MemberSnapshotBenchmarks
{
    [MemoryDiagnoser]
    [SimpleJob(RunStrategy.Throughput, launchCount: 2, warmupCount: 3, iterationCount: 8)]
    public class MemberSnapshotReadsAndWrites
    {
        [Params(-1, 0, 1, 16, 1024)] public int EntryCount { get; set; }
        [Params(false, true)] public bool IgnoreCaseInput { get; set; }
        private Dictionary<string, string> input;
        private MemberParametersV4 member;
        private TeamResponse team;

        [GlobalSetup]
        public void Prepare()
        {
            input = SnapshotInput.Create(EntryCount, IgnoreCaseInput);
            member = new MemberParametersV4 { custom_data = input };
            team = new TeamResponse { CustomData = input };
        }

        [Benchmark] public Dictionary<string, string> ReadV4() => MemberOperations.Read(member);
        [Benchmark] public Dictionary<string, string> ReadV5() => MemberOperations.Read(team);
        [Benchmark] public void WriteV4() => MemberOperations.Write(member, input);
        [Benchmark] public void WriteV5() => MemberOperations.Write(team, input);
    }

    [MemoryDiagnoser]
    [SimpleJob(RunStrategy.Throughput, launchCount: 2, warmupCount: 3, iterationCount: 8, invocationCount: 1)]
    public class MemberSnapshotEdits
    {
        internal const int BatchSize = 32;
        [Params(-1, 0, 1, 16, 1024)] public int EntryCount { get; set; }
        [Params(false, true)] public bool IgnoreCaseInput { get; set; }
        internal MemberParametersV4[] Members { get; private set; }
        internal TeamResponse[] Teams { get; private set; }

        [IterationSetup(Target = nameof(EditAssignV4))]
        public void PrepareV4()
        {
            var input = SnapshotInput.Create(EntryCount, IgnoreCaseInput);
            Members = new MemberParametersV4[BatchSize];
            for (var index = 0; index < Members.Length; index++)
                Members[index] = new MemberParametersV4 { custom_data = input };
        }

        [IterationSetup(Target = nameof(EditAssignV5))]
        public void PrepareV5()
        {
            var input = SnapshotInput.Create(EntryCount, IgnoreCaseInput);
            Teams = new TeamResponse[BatchSize];
            for (var index = 0; index < Teams.Length; index++)
                Teams[index] = new TeamResponse { CustomData = input };
        }

        [Benchmark(OperationsPerInvoke = BatchSize)]
        public void EditAssignV4()
        {
            foreach (var member in Members) MemberOperations.EditAssign(member);
        }

        [Benchmark(OperationsPerInvoke = BatchSize)]
        public void EditAssignV5()
        {
            foreach (var team in Teams) MemberOperations.EditAssign(team);
        }
    }

    [MemoryDiagnoser]
    [SimpleJob(RunStrategy.Throughput, launchCount: 2, warmupCount: 3, iterationCount: 8)]
    public class SnapshotCopyControls
    {
        [Params(-1, 0, 1, 16, 1024)] public int EntryCount { get; set; }
        [Params(false, true)] public bool IgnoreCaseInput { get; set; }
        private Dictionary<string, string> input;
        private Dictionary<string, string> normalized;

        [GlobalSetup]
        public void Prepare()
        {
            input = SnapshotInput.Create(EntryCount, IgnoreCaseInput);
            normalized = SnapshotCopies.Loop(input);
        }

        [Benchmark] public Dictionary<string, string> WriteLoop() => SnapshotCopies.Loop(input);
        [Benchmark] public Dictionary<string, string> WritePresized() => SnapshotCopies.Presized(input);
        [Benchmark] public Dictionary<string, string> ReadLoop() => SnapshotCopies.Loop(normalized);
        [Benchmark] public Dictionary<string, string> ReadDictionaryCopy() => SnapshotCopies.AlreadyNormalized(normalized);
    }
}