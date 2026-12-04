# Export a member's tracking history

Set `ROUTE4ME_API_KEY` in your environment. The command sends it in the bearer header and never includes it in a URL or command argument.

```sh
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- tracking-history-export --help
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- tracking-history-export <member-id> csv <start-unix-seconds> <end-unix-seconds> <new-output-file> --async
```

Supply your member ID, an explicit custom time range in nonnegative Unix seconds, and a new file path in an existing directory. Select `csv`, `json` or `xml`. Omit `--async` to use the synchronous SDK method. The example makes one GET request to `/modules/api/v5.0/tracking-history/export` with `time_period=custom` and `download=true`. It does not start a POST export job or poll job status.

`TrackingHistoryManagerV5.ExportTrackingHistory` and `ExportTrackingHistoryAsync` return raw `byte[]` file content and the existing SDK error result. Empty files remain empty arrays, and non-UTF-8 bytes, BOMs and line endings are preserved. No format parsing, row counting, text transcoding or content-type inference occurs. The service owns file validity; successful bytes are returned unchanged even when the requested format does not match the contents. Responses are buffered in memory, so the API is not a streaming download interface.

`TrackingHistoryExportQuery` supports all twelve documented optional filters: `DeviceId`, `MemberId`, `Format`, `TimePeriod`, `LastPosition`, `StartDate`, `EndDate`, `ShowCd`, `ShowMmd`, `RouteId`, `Download` and `TimeZone`. Null omits a filter; zero and false are sent explicitly. Member IDs and Unix seconds use 64-bit integers with invariant formatting. The example exposes the member/time-range subset; callers can use the manager directly for the other filters.

Help, invalid arguments, an existing output file and a missing key send no request. The example creates the output file without overwriting an existing file, saves the exact bytes and prints only the byte count. It does not print member IDs, coordinates, file contents, output paths or raw error details. HTTP/read failures do not create the file. A filesystem failure during writing can leave a partial new file for the caller to inspect. Exit codes: 0 for help or a saved file, 1 for an export/write failure, and 2 for invalid input or missing credentials.

Contract: [pinned public tracking-history OpenAPI](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/tracking-history.json), GET `/export`. Its production V5 server and bearer security option establish the path and authentication; its 200 response describes raw file content and 406 describes validation failure. Hosted tests use only synthetic in-memory responses and temporary test files, with no provider calls.
