# Query serialization benchmark scaffold

This opt-in .NET 10 consumer project calls the real public `GenericParameters.Serialize()` implementation. It is not in the SDK solution and is not referenced by any production or test project. It adds no SDK behavior changes. BenchmarkDotNet is pinned to **0.15.8**. This is preparation for #294 and #292, not benchmark results or evidence of an improvement.

| Workload | Contents |
| --- | --- |
| Small | Nine annotated properties, zero additional collection pairs, one copy of a synthetic search string |
| Typical | The same properties, eight additional collection pairs, eight copies of the search string |
| Large | The same properties, 64 additional collection pairs, 64 copies of the search string |
| Repeated types | 32 preconstructed instances of one caller-defined parameter type per invocation |
| Mixed types | 32 instances cycling through that type and two inherited consumer types, each adding one annotated property |

Every input also includes duplicate collection/property names, a space-containing value, Unicode and query delimiters, nullable booleans, an emitted numeric default, an emitted null and an omitted null. Batch entries vary their scalar values. Cases select numeric or textual booleans and `en-US` or `fr-FR` culture. The baseline was authored against SDK revision `8e08f8eb8253a8473cc7f340e1ea148041ed237a`. Verification accepts either that revision's `?&` prefix or the corrected `?` from [PR #277](https://github.com/route4me/route4me-net-core/pull/277), consistently across all cases; every payload byte and its .NET 10 property order must match exactly. Explicit default emission is compatible with [PR #276](https://github.com/route4me/route4me-net-core/pull/276). Record these behavior revisions when comparing performance.

Warm cases preconstruct and serialize the inputs in global setup. A measured invocation makes 32 calls and consumes every output's length; `OperationsPerInvoke=32` reports cost per serialization, including the small loop/length-accumulation overhead. Two launches, three warmup iterations and eight measured iterations are configured; BenchmarkDotNet chooses the warm invocation count. MemoryDiagnoser supplies warm allocated bytes per operation and GC counts.

Cold cases preconstruct one input without serializing or URL-encoding during setup. `ColdStart` uses five fresh launches, no warmup, one iteration and one invocation per launch. They measure the first serialization after input construction, including relevant first-use/JIT costs, not total process startup. Cold cases intentionally omit MemoryDiagnoser: its extra workload iteration would report allocations after the first serialization. The [pinned job configuration](https://github.com/dotnet/BenchmarkDotNet/blob/1e8238ef6c08e18821edae83ac8d6b0a2bb1bb98/src/BenchmarkDotNet/Attributes/Jobs/SimpleJobAttribute.cs) and [extra-statistics implementation](https://github.com/dotnet/BenchmarkDotNet/blob/1e8238ef6c08e18821edae83ac8d6b0a2bb1bb98/src/BenchmarkDotNet/Engines/Engine.cs) define these semantics.

## Functional verification only

The hosted workflow builds this project and runs `--verify` on Windows and Ubuntu. That mode checks 804 complete serialized strings and 24 batch results against explicit expected order/values and an independent fixture encoder with a literal golden query. It invokes no BenchmarkDotNet runner, clock, allocation counter or profiler. It does not validate benchmark execution, timing stability or performance. No credentials or HTTP calls are used.

## Later authorized measurements

Measurements are separate from this PR's build/correctness CI and require explicit `--benchmark warm` or `--benchmark cold` selection. Run them only in an environment where you have authorization, observing applicable resource and budget limits. This project does not provision workers or grant authorization. With no arguments it prints help and runs nothing.

On an authorized worker, from the checkout root, build in Release and run warm and cold cases separately. For example, the following shell commands are **measurement-worker instructions**, not local or CI commands:

```sh
dotnet build benchmarks/QuerySerialization/QuerySerialization.Benchmarks.csproj -c Release
dotnet run --no-build -c Release --project benchmarks/QuerySerialization/QuerySerialization.Benchmarks.csproj -- --benchmark warm --filter '*' --artifacts /authorized/scratch/query-warm
dotnet run --no-build -c Release --project benchmarks/QuerySerialization/QuerySerialization.Benchmarks.csproj -- --benchmark cold --filter '*' --artifacts /authorized/scratch/query-cold
```

Replace the artifact locations with the worker's authorized scratch paths. Select a smaller BenchmarkDotNet filter when the execution budget requires it; record the exact selection. Do not override the cold job's invocation, iteration, warmup or strategy settings when claiming first-serialization results.

For each baseline/candidate pair, preserve full source revision and dirty status, package versions, exact commands and filters, runtime/SDK, OS/architecture and CPU, power/virtualization constraints, culture, workload parameters, launch/iteration settings and raw BenchmarkDotNet artifacts. Compare both revisions on the same worker with repeated independent runs; report variation and small-input regressions as well as any benefit. No baseline measurement has been recorded here.

This first scaffold measures the whole serializer on three bounded consumer types. It does not isolate reflection from formatting/encoding, measure growing-type cache retention or unloading, report peak/retained memory, or provide allocation measurements for the cold first call. Those remain follow-up measurement work under #294/#292; a no-change result is valid.
