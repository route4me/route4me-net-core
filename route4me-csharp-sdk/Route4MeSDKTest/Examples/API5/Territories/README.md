# V5 territories collection

Set `ROUTE4ME_API_KEY` in your environment, then explicitly invoke the example:

```sh
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- territories-v5 --help
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- territories-v5 --lat 0 --lng 0 --addresses true --orders false --addresses-count true --orders-count true --async
```

Replace coordinates with your desired point. The command makes one GET request to the production V5 `/territories` resource using bearer authentication. An explicit `territories-v5` command without filters requests the collection without filters. `--async` selects the asynchronous SDK method; the default uses the synchronous method. Help, invalid arguments, and a missing environment key send no request.

All nine documented filters are available: `--lat`, `--lng`, `--date`, `--addresses`, `--orders`, `--scheduled-start`, `--scheduled-end`, `--addresses-count`, and `--orders-count`. Dates are passed unchanged to the service. Coordinates require invariant decimal notation; Boolean filters require `true` or `false`. An omitted filter is different from an explicit false or zero.

The example prints the returned `results` collection, including territory shapes and any supplied address/order IDs and counts. Missing counts remain absent; zero remains zero. IDs and counts use 64-bit integers. This example does not run automatic-territory jobs or call the legacy V4 territory methods.

Contract: [pinned public territories OpenAPI](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/territories.json), GET `/territories`, `ResponseAll` and `ResponseOne`.
