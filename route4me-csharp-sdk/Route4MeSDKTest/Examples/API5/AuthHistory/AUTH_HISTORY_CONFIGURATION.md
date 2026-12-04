# Read authentication-history API configuration

`AuthHistoryManagerV5.GetApiConfiguration(out error)` and `GetApiConfigurationAsync()` read `GET https://wh.route4me.com/modules/api/v5.0/auth-history/apiconf` using a bearer header. This operation has no request parameters and retrieves configuration, not authentication-history events.

`AuthHistoryConfigurationResponse.ApiCapabilities` contains `string[] SortableFields`, `string[] FilterableFields` and nullable `bool Search`. `ApiPreferences` contains nullable `bool ForceServerSideSearch`, `PartialLoad` and `SimplePagination`. False is preserved; omitted/null flags remain null. Missing arrays remain distinct from empty arrays. These are dedicated models; route datatable configuration APIs and models are unchanged.

The opt-in example helps select field discovery, search and pagination behavior without displaying field names, credentials, events or raw response errors. Set `ROUTE4ME_API_KEY` in the environment and run from the repository root:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- auth-history-config --help
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- auth-history-config
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- auth-history-config --async
```

The command makes one configuration read and prints two field counts and four yes/no/unspecified flags. Missing arrays print `unspecified`; empty arrays print `0`. Missing configuration sections or a transport/parse error produce an unavailable result. Unknown arguments and missing credentials fail before transport; `--help` requires no key. Selecting this command returns before the existing example dispatcher, so it does not execute other examples.

Contract sources: [pinned official OpenAPI](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/member-authentications.json) and [pinned cURL configuration response](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/API_5/Windows/MemberAuthentications/member_get_capabilities_RESPONSE.json). Validation builds this example and exercises the public methods with in-memory HTTP responses; no live service calls are used.
