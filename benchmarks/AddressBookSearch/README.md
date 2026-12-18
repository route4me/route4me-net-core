# Address-book search mapping

This standalone consumer exercises `SearchAddressBookLocation` and `SearchAddressBookLocationAsync` on #269's corrected mapping baseline, commit `9a1a15ef08327c5a7a404fd217ef24db2f8c8f13`. It installs an in-memory handler in a fresh process before creating the SDK client. A cached client or preconfigured handler causes setup to fail. All responses and inputs are synthetic.

## Hosted verification

Run `dotnet run -c Release -- --verify` from this directory. The Windows and Ubuntu workflow runs this mode. It checks 108 public calls:

- 96 searches cover four row counts (0, 1, 32, 256) and three widths (1, 4, 8). Each combination uses the API projection twice, a reordered CLR projection, then the initial projection again. Each request runs through both public methods. Checks compare raw field names, row order and values, mapped properties and exact diagnostics.
- Six searches cover exact duplicates with a trailing column and an unknown name, distinct aliases writing the same property, and null complex fields.
- Six searches exercise the inputs to the retained-memory experiment. Verification does not collect garbage for that experiment.

The untimed checks also validate the decoder and mapper used by the measurement controls against the known fixtures. The SDK package and solution do not reference this project.

## Opt-in measurements

For a separately authorized comparison, use the **same workload revision** with each SDK revision and run from this directory in separate fresh processes:

```sh
dotnet run -c Release -- --benchmark --filter '*AddressSearchBenchmarks*'
dotnet run -c Release -- --retention repeated
dotnet run -c Release -- --retention distinct
```

The BenchmarkDotNet cases process two responses per invocation and report results per operation. The two calls repeat the same projection or switch from API names to CLR names in reverse order. Input construction and payload encoding occur in setup. Public cases include request serialization, in-memory transport, decoding and mapping. The decoder control reads a new stream for each existing payload with the SDK's JSON reader. The mapping control calls the production mapper on a previously decoded response using a delegate bound once during setup. Its zero-row case exercises column resolution and fixed setup without row conversion. Public searches with a zero total bypass the mapper. Use profiles alongside the row/width matrix to attribute costs.

The retained-memory mode compares repeated projections with many distinct lists containing a synthetic unknown field. It discards consumer-held inputs and results and records process-wide managed live bytes after full collections at 100, 1000 and 5000 requests. Keep each mode in its own process. Use repeated runs and heap ownership evidence before attributing a retained object to the mapper.

Record SDK and workload revisions, runtime, architecture, input sizes, repetitions, launch settings and variation. BenchmarkDotNet reports allocation per operation and collections alongside elapsed time. Preserve the raw response, mapped contacts and warning text and check small inputs before proposing a production change.

Part of [#371](https://github.com/route4me/route4me-net-core/issues/371).
