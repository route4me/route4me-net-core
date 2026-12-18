# Member custom-data snapshot workloads

This separate consumer project exercises `MemberParametersV4.custom_data` and `TeamResponse.CustomData` through their public getters and setters. It is outside the SDK solution and package and changes no SDK implementation, public API, request or response model. It uses synthetic strings and dictionaries only: no clients, requests, credentials, service fixtures or external providers.

The project pins BenchmarkDotNet **0.15.8**, matching the existing query and CSV workloads. Running it without arguments prints usage. `--verify` runs correctness checks without BenchmarkDotNet, timers, allocation measurements or profiling. `--benchmark` is a separate, explicit entry point for future authorized measurements. This PR supplies a workload, not performance results or an optimization.

## Workload boundaries

| Workload | Operation | Preparation outside the operation |
| --- | --- | --- |
| `MemberSnapshotReadsAndWrites.ReadV4/ReadV5` | One public getter; returns the isolated snapshot | Create the model and assign its source dictionary once |
| `MemberSnapshotReadsAndWrites.WriteV4/WriteV5` | One public setter; no subsequent getter or serializer | Create the model and the caller-owned dictionary once |
| `MemberSnapshotEdits.EditAssignV4/EditAssignV5` | For each of 32 models: read, edit one key, assign back | Reset every model to the selected input before each iteration |
| `SnapshotCopyControls.WriteLoop/WritePresized` | Copy and normalize the same caller values with or without destination capacity | Generate source data once |
| `SnapshotCopyControls.ReadLoop/ReadDictionaryCopy` | Copy the same already-normalized entries using a loop or the dictionary constructor | Normalize the source once |

Every matrix uses `EntryCount = -1, 0, 1, 16, 1024`; `-1` means a null dictionary, while `0` means a nonnull empty dictionary. Inputs use either ordinal or ordinal-ignore-case comparison. Keys are unique and stable; values cycle through null, empty, Unicode/escaped text, an ISO-looking string and a 128-character string. The input comparer matters at assignment; the stored dictionaries and returned snapshots use ordinal case-sensitive keys. No null key is manufactured: the public `Dictionary<string,string>` type rejects it before reaching the SDK.

Edit batches use exactly one invocation per iteration and 32 operations per invocation. Targeted `IterationSetup` methods seed only the model being measured, including fresh null and empty dictionaries. Each model is edited once, so null/empty-to-first-key cycles remain those transitions on every iteration. No reset setter, construction or verification is inside the measured batch. The pinned [BenchmarkDotNet engine](https://github.com/dotnet/BenchmarkDotNet/blob/v0.15.8/src/BenchmarkDotNet/Engines/Engine.cs) also performs iteration setup before its extra GC-statistics measurement. Setup still affects the prepared heap; this workload does not measure cold startup or peak/retained memory.

Read and write operations repeat against prepared state. Read inputs have already undergone setter normalization; write inputs still contain their original null values. The normalized-copy control deliberately requires already-normalized values and cannot be substituted directly for a public setter. These are consumer-only experiments, not proposed production implementations. Compare matching operations and inputs, not unrelated read/write/control timings.

## Hosted correctness

Windows and Ubuntu CI build this consumer and invoke only `--verify`. The verifier covers:

- **60 public member cases:** two SDK models, five input sizes, two input comparers and three operation types. Checks include null versus empty, null-to-empty normalization, exact strings, ordinal keys, two independent snapshots, later caller edits, clearing a previous value with null and read-edit-assign persistence.
- **40 copy-control comparisons:** four copying paths over the ten input configurations, preserving values, key spelling/order and isolation.
- **180 serialized comparisons:** all 60 public cases through the SDK's DataContract serializer/fallback and both Newtonsoft serializer entry points. Each result is compared with a normalized public-model reference, and its `custom_data` member is checked independently. The default serializer emits explicit `custom_data: null` for V4's inferred contract; V5's annotated contract and both Newtonsoft routes omit null custom data. Every nonnull case uses the exact `custom_data` name and a JSON object with exact string values.
- **40 reset edit batches:** ten input configurations, two SDK models and two consecutive prepare/run cycles. Each batch has 32 models; both initial and edited states are checked through the public properties. This executes the same batch entry points used by the opt-in workload.

The workflow also retains #348's eight public snapshot tests. No benchmark or profiler is dispatched by CI. A successful verification does not establish a performance improvement or close #343, #292 or #144.

## Future authorized comparison

Run these only on a separately authorized measurement worker. Start in the workload directory so generated BenchmarkDotNet artifacts are covered by its `.gitignore`:

```sh
cd benchmarks/MemberSnapshots
dotnet run -c Release -- --verify
dotnet run -c Release -- --benchmark --filter '*MemberSnapshotReadsAndWrites*'
dotnet run -c Release -- --benchmark --filter '*MemberSnapshotEdits*'
dotnet run -c Release -- --benchmark --filter '*SnapshotCopyControls*'
```

Jobs specify two launches, three warmup iterations and eight measured iterations, with memory diagnostics enabled. The edit job fixes one invocation and reports per-model results for the 32-model batch; do not override its invocation count without also redesigning the reset boundary. Short batches can have substantial variation. Preserve the workload revision and settings when comparing candidates; increase sampling only under the separate measurement authorization and apply the same protocol to both versions.

Build this identical harness against baseline and candidate SDK revisions on the same worker. Record both SDK SHAs, harness SHA, runtime, architecture, OS, processor and GC settings, BenchmarkDotNet version, parameters, repetition counts, allocation/collection results and timing variation. Keep generated artifacts out of commits. Include small inputs and a no-change outcome when results do not justify an SDK change. Cold initialization, retained-memory profiles, concurrent callers and broader consumer workloads remain separate investigations.

Refs [#343](https://github.com/route4me/route4me-net-core/issues/343), [#292](https://github.com/route4me/route4me-net-core/issues/292), [#144](https://github.com/route4me/route4me-net-core/issues/144). The branch is based on #348's documented snapshot semantics and must retain the ordinary dependency/review gate.
