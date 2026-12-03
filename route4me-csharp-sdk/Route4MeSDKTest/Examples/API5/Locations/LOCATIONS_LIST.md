# List locations

From the repository root, set `ROUTE4ME_API_KEY` in your environment and run:

```sh
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- locations-list
```

The example calls `LocationManagerV5.GetLocationsList` once for page 1 with up to ten locations. It prints each returned address ID and alias. To request another page, change `Page` in `LocationListExample.cs`.

