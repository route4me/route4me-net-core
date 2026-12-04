# Bulk contact batching investigation

This opt-in BenchmarkDotNet 0.15.8 consumer investigates the corrected bulk-removal path from #266 at `590ddfc12e96ea64b4ca463327cddb7595f63951`. It is outside the SDK solution/package and changes no production code. All requests use an in-memory handler with synthetic IDs and no credentials. There are no performance results or live deletion calls.

This PR is a draft based on #266. Do not merge it into that dependency branch. After #266 merges, retarget to master and repeat the hosted checks there. The existing four #266 regressions are run separately and unchanged by this scaffold. The normal master-only quality/provider/release workflows do not trigger for the stacked base; the new workflow supplies equivalent solution formatting/build checks, and existing provider/release exclusions remain inherited.

## Hosted equivalence checks

CI runs `--verify` only on Windows and Ubuntu. It verifies 108 partition outputs, 301 calls to `FastBulkRemoveContacts.RemoveAddressBookContacts`, and 72 prepartitioned dispatch controls through `Route4MeManagerV5.RemoveAddressBookContacts`. The matrix includes empty/single/exact/remainder inputs, small and 300-ID chunks, duplicates across boundaries, accepted/mixed HTTP responses, repeat calls, arrays and materialize-once input adapters. It compares actual request paths, bodies, request count, chunk membership, within-chunk order and duplicate multiplicity with independently checked partition invariants.

The SDK accepts `long[]`, not `IEnumerable<long>`. One-shot sequences therefore belong to the harness input adapter and standalone partition model. Their enumeration count is checked, and the models must own independent arrays rather than reuse a mutable chunk buffer. This is not a new SDK overload. Separate controls check fully rejected requests, transport exceptions, the current HTTP-200/`status:false` behavior, transitions through empty calls, and deterministic overlapping calls on the same and separate instances. The latest-started call owns the public progress property; each caller keeps its own return value. No global request ordering or minimum degree of parallelism is assumed. Captured chunk values are checked again after overlapping callers finish.

Totals preserve the current public method's error criterion: they count input IDs in requests acknowledged without an SDK error, including duplicates. HTTP 200 with a false status body currently counts as acknowledged because the synchronous request method discards that body result. No test treats HTTP 202 as completed deletion. This scaffold neither validates actual deletions nor resolves the separate status/completion contract decision. Failed requests currently leave the bulk method's out-error string empty; that behavior is characterized, not endorsed as a new error contract.

## Separately authorized comparisons

Only an authorized measurement worker should run these opt-in commands, after correctness checks:

```sh
dotnet run -c Release --project benchmarks/BulkBatching/BulkBatching.Benchmarks.csproj -- --benchmark partition --filter '*'
dotnet run -c Release --project benchmarks/BulkBatching/BulkBatching.Benchmarks.csproj -- --benchmark public --filter '*'
```

The partition comparison uses the same prebuilt array for both methods. `CorrectedArrayCopyModel` mirrors #266's preprocessing; `SinglePassModel` is an unmeasured bounded-list alternative confined to this project. Both produce all independently owned chunk arrays before returning. These models isolate partition work but do not instrument the SDK. No winner is assumed, and the candidate is not used by any production/public bulk operation.

The public comparison has three separately labeled operations:

- `PublicArrayInput` calls the actual corrected public bulk method with prebuilt IDs.
- `MaterializeOnceThenPublicCall` also includes constructing/enumerating a fresh one-shot adapter into the array required by that same method.
- `PrepartitionedPublicRequests` dispatches already prepared chunks through the real public request method, using the same `Environment.ProcessorCount` parallelism limit and atomic successful-ID aggregation. It is a dispatch control, not an alternate SDK bulk API.

The complete public operations include SDK partitioning (except the dispatch control), scheduling, manager construction, serialization/deserialization, deterministic in-memory responses and harness response cleanup. The handler parses request IDs to select deterministic outcomes and route overlapping operations, so its cost remains in these measurements. Detailed wire-equivalence assertions are disabled during measurement. Inputs/prepartitioned controls are built before measurement; fixture arrays remain resident. The handler has no artificial network delay. Do not subtract benchmark means and label the difference pure preprocessing or transport time: scheduling, allocation, instrumentation and GC can interact. Use the isolated models and a profiler for attribution.

For a fair SDK before/after comparison, use two isolated authorized source checkouts, one at the corrected baseline and one at the proposed SDK candidate, with this exact same harness revision copied into each. Keep the relative project reference pointed at each intended SDK source, compile separately, run `--verify` on both, and run matching public cases with identical parameters on the same worker/runtime. Record both SDK commits and the harness commit, dependencies, OS/runtime/architecture, processor count, GC mode, input/chunk sizes, duplicate/response patterns, launch/iteration variation and profiler settings. Do not compare against the unfixed master counter as a performance baseline.

Two launches, three warmups and eight iterations plus MemoryDiagnoser are configured. Cross-thread allocations, peak retained memory and preprocessing/transport attribution still need separately authorized profiling. No timing, allocation run, profiler or explicit GC collection runs in hosted correctness mode. This issue remains open pending measured evidence and any justified production proposal.

[Batching investigation](https://github.com/route4me/route4me-net-core/issues/298) · [Counter prerequisite](https://github.com/route4me/route4me-net-core/pull/266) · [Performance baseline](https://github.com/route4me/route4me-net-core/issues/292)
