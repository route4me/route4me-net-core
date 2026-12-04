# CSV import and validation workloads

These workloads exercise the existing `FastFileReading.readingChunksFromLargeCsvFile` and `FastValidateData.readLargeContactsCsvFile` methods against generated, synthetic CSV files. The benchmark project is separate from the SDK solution and package.

## Hosted correctness checks

The Windows and Ubuntu jobs build the consumer and run `--verify`. They cover narrow and wide headers, valid and invalid color values, empty files with headers, single rows, multiple chunks, non-ASCII text, numeric conversions, string truncation and blank fields. They check emitted row order, exact validation messages, the enabled and disabled diagnostic paths, and mutations of the public static mapping between calls and from a chunk callback. Validation of multiple chunks may run concurrently, so the checks compare diagnostic counts and contents across chunks and exact output order for a single invalid row, including reversing the configured validation fields. Case-sensitive header errors are checked before any chunk can escape.

## Measuring on an authorized worker

From the repository root, use these commands for the desired workload.

```sh
dotnet run -c Release --project benchmarks/CsvDispatch -- --verify
dotnet run -c Release --project benchmarks/CsvDispatch -- --benchmark --filter '*ContactCsvBenchmark*'
dotnet run -c Release --project benchmarks/CsvDispatch -- --benchmark --filter '*ColumnLookupBenchmark*'
```

The public benchmarks open and parse a prepared file on each invocation. File generation and deletion are outside the measured work. Each file contains one or 2,048 contacts with two or eight mapped fields. The validation variants use the same output sink. Enabling diagnostics exercises validation, message formatting and writes to that sink. Terminal or filesystem logging costs require a separate workload. Expect operating-system file caching during repeated runs. The public importer and validator are measured independently.

The column lookup comparison isolates repeated header searches, dictionary lookups, property reflection and underlying type selection. Both variants skip blank cells. The alternative pays its column setup cost on every file and resolves the type on the first nonblank cell. Both return a column-sensitive checksum, which hosted verification checks against the intended types. This comparison excludes DTO construction, value conversion, CSV I/O, validation and diagnostics. It uses a stable mapping within each invocation. A future SDK candidate must also account for changes a caller makes during chunk callbacks.

For a proposed SDK change, build the same harness revision against both SDK checkouts, verify both, and run the matching public workloads on the same worker with identical runtime, processor count, GC and storage settings. Record commits, environment, timing variation, allocations and collections. The one-row case includes per-file setup. Fresh process startup, peak retained memory, alternate cultures and hardware counters require separate controlled measurements. No comparative performance results have been recorded. [Investigation #300](https://github.com/route4me/route4me-net-core/issues/300)
