# Route-update lookup workloads

This standalone project calls the public synchronous and asynchronous whole-route update methods against an in-memory HTTP handler. It uses synthetic addresses and a fixture key. The project is outside the SDK solution and package.

`--verify` exercises 8, 96 and 512 original stops with either one edited stop or one quarter of the route. It checks nine workloads through each method twice, for 216 calls. It compares the returned route and stop order, selected IDs, aliases and address text, and the sequence of actual PUT paths, query fields and JSON bodies. The fixtures cover ID matches, misses, text fallback, ID precedence when the text points elsewhere, duplicate IDs in both inputs, repeated matches to the first of two equal texts, null IDs, null versus empty address text and case-sensitive text equality. The successful handler returns the synthetic updated address, so later edits see the updated route. The harness resets both input arrays on each call.

CI runs only `--verify`. An authorized measurement worker can run:

```sh
dotnet run -c Release --project benchmarks/RouteUpdates -- --benchmark --filter '*'
```

The benchmark times one complete public call, including input deduplication, resequencing comparisons, property comparisons, any JSON serialization/deserialization and the in-memory writes for that workload. Inputs and response bytes are built before measurement. Detailed wire assertions run only in verification mode. Compare like workloads on the same worker and runtime, recording the source commit, SDK/runtime versions, architecture, GC settings, launch/iteration variation and bytes allocated per call. Use a profiler to attribute the cost to destination matching separately from deduplication and JSON work. The benchmark does not count internal comparisons or measure network latency. No performance results or changes to the production algorithm are included.

[Route update investigation](https://github.com/route4me/route4me-net-core/issues/295) · [SDK performance baseline](https://github.com/route4me/route4me-net-core/issues/292)
