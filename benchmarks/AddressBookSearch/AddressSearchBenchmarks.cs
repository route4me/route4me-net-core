using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;
using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDKLibrary.DataTypes;

namespace Route4Me.AddressSearchBenchmarks;

[MemoryDiagnoser]
[SimpleJob(RunStrategy.Throughput, launchCount: 2, warmupCount: 3, iterationCount: 8)]
public class AddressSearchBenchmarks
{
    [Params(0, 1, 32, 256)] public int Rows { get; set; }
    [Params(1, 4, 8)] public int Fields { get; set; }
    [Params(false, true)] public bool ChangeProjection { get; set; }

    private SearchInput first, second;
    private SearchAddressBookLocationResponse firstDecoded, secondDecoded;
    private SearchTransport transport;

    // Bind once, outside measurement. This control exercises the mapper on #269, without
    // changing its access level or including the HTTP request and JSON decoder.
    internal delegate List<AddressBookContact> Mapper(SearchAddressBookLocationResponse response, out string error);
    internal static readonly Mapper Map = typeof(Route4MeManager)
        .GetMethod("ConvertSearchAddressBookContacts", BindingFlags.Static | BindingFlags.NonPublic)
        ?.CreateDelegate<Mapper>() ?? throw new MissingMethodException("Expected the corrected address search mapper from PR #269.");

    [GlobalSetup]
    public void Prepare()
    {
        transport = SearchTransport.Instance;
        first = SearchInput.Create(Rows, Fields, false);
        second = ChangeProjection ? SearchInput.Create(Rows, Fields, true) : first;
        firstDecoded = first.Decode();
        secondDecoded = ChangeProjection ? second.Decode() : firstDecoded;
    }

    [Benchmark(OperationsPerInvoke = 2)]
    public int PublicSync()
    {
        transport.Search(first, out var a, out _);
        transport.Search(second, out var b, out _);
        return a.Count + b.Count;
    }

    [Benchmark(OperationsPerInvoke = 2)]
    public async Task<int> PublicAsync()
    {
        var a = await transport.SearchAsync(first).ConfigureAwait(false);
        var b = await transport.SearchAsync(second).ConfigureAwait(false);
        return a.Item2.Count + b.Item2.Count;
    }

    [Benchmark(OperationsPerInvoke = 2)]
    public int MapDecodedRows() => Map(firstDecoded, out _).Count + Map(secondDecoded, out _).Count;

    [Benchmark(OperationsPerInvoke = 2)]
    public int DecodeOnly() => first.Decode().Results.Count + second.Decode().Results.Count;
}
