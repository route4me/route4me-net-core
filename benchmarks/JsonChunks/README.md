# Chunked JSON import workloads

This standalone BenchmarkDotNet 0.15.8 consumer calls the existing public `FastFileReading.readingChunksFromLargeJsonFile` and `ReadingChunksFromLargeJsonFileAsync` methods on synthetic temporary files. It is outside the SDK solution and package, adds no production references, and makes no HTTP calls. It includes no candidate algorithm or performance results.

## Untimed correctness mode

The hosted Windows and Ubuntu workflow builds this project and runs only `--verify`. No BenchmarkDotNet measurement, profiler, allocation estimate, stopwatch or explicit GC collection runs in that mode.

The matrix covers 0, 1, 16, 17, 300 and 601 rows; address padding of 32 and 1024 characters; chunk sizes of 1, 16 and 300; and both retain/discard consumers. Each combination exercises both public readers twice, for 288 reads. The input has reordered properties, unknown fields, omitted optional values, empty strings, leading-zero ZIP strings, quotes, backslashes, slashes, CR/LF, tabs, other escaped controls, accented text, Japanese text and a supplementary Unicode character. An independent string-escaping oracle compares exact output text, property order, chunk boundaries, row order and retained earlier event arguments/payloads. It checks the consumer character total and exactly one completion after the final partial chunk.

A further 29 public reads cover empty files, whitespace, empty arrays/envelopes, missing/null versus empty addresses, root arrays, UTF-8 and UTF-16 BOMs, sequential subscribers, yielding asynchronous subscribers, no chunk subscribers, malformed syntax before/after a complete chunk, synchronous handler throws, faulted/yielding/canceled handler tasks and completion-handler failures. Checks preserve exception identity or cancellation token, already-delivered chunks, absence of later subscribers/completion after failure, and file release after success or failure. The exact expected total is **317 reads per hosted OS**.

The synchronous event contract uses ordinary synchronous delegates. The asynchronous event contract uses delegates returning a non-null `Task`; `async void` and null task results are not supported consumer patterns in this harness. Both readers raise the same synchronous completion event. Existing behavior accepts empty/whitespace input and skips null/missing `ADDRESS` while retaining an empty address. These are compatibility observations, not claims of strict document validation. Input shape is limited to a root address array or one `rows` array; unrelated or nested arrays, invalid chunk sizes and a new input-validation contract are outside this investigation.

## Opt-in measurement mode

Run measurements only on a separately authorized measurement worker after correctness verification:

```sh
dotnet run -c Release --project benchmarks/JsonChunks/JsonChunks.Benchmarks.csproj -- --benchmark --filter '*'
```

The matrix has 17 or 601 rows, 32 or 1024 padding characters, chunks of 1/16/300 rows, and retain/discard consumers. Padding is additional address text, not a claim about total row bytes. UTF-8 input creation and expected-data generation happen before measurement; expected strings are not retained in measurement mode. Each measured invocation creates a reader and event subscriptions, opens/reads/closes one file, deserializes and reserializes addresses, constructs/emits chunks, and returns the total emitted character count. It includes file access and consumer overhead; it does not isolate string copying. Files will normally benefit from the OS cache after preparation/warmup. The async entry point still uses the SDK's existing synchronous per-record deserialization.

Discard mode retains no payloads after each handler. Retain mode holds every payload from the current read until the next invocation starts; the reusable list capacity remains allocated. It models within-read retention, not an unbounded backlog across files. There is no parsing or expected-output validation inside measured handlers. Two launches, three warmups and eight measured iterations are configured with MemoryDiagnoser for allocated bytes and GC collection statistics.

Before claiming an improvement, compare baseline and candidate revisions on the same worker/runtime and workload. Record source commits, SDK/runtime and dependency versions, OS/architecture, GC mode, input rows and UTF-8 byte size, padding, chunk size, retention mode, launch/iteration variance and profiler settings. Throughput and allocated bytes/GC statistics do not establish peak live memory, large-object collection attribution or bytes copied. Those require a separately authorized profiler run and attribution that distinguishes parsing, serialization, string construction, file I/O and consumer retention. No such measurements have been performed by this change.

[Chunked import investigation](https://github.com/route4me/route4me-net-core/issues/296) · [Performance baseline](https://github.com/route4me/route4me-net-core/issues/292)
