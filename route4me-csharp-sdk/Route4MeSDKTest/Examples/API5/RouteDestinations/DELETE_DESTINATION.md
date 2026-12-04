# Delete one route destination

`RouteDestinationsManagerV5.DeleteDestination` and `DeleteDestinationAsync` send `DELETE https://wh.route4me.com/modules/api/v5.0/route-destinations/{id}` with bearer authentication and an empty body. `Route4MeManagerV5` exposes the same methods. Supply a positive integer destination ID; the methods accept the full positive `Int64` range and format it independently of the current culture.

The result is a Newtonsoft `JObject` containing the returned destination fields. The published schema and captured response use fields such as `route_destination_id`, `dst_lat`, `dst_lng`, and `EXT_FIELD_custom_data`. The existing GET resource is a different presentation model, so these deletion methods preserve the JSON object instead of changing that model. Unknown fields, explicit nulls, false values and zero values remain available. Date-looking strings remain strings; numeric values use JSON.NET's normal numeric representation. This is parsed JSON, not a byte-for-byte copy of the response.

Both methods return request or JSON-reading failures through `ResultResponse`. A JSON `null` response is a reading error because the contract requires an object. Explicit null fields within an object remain intact. An empty object remains empty. Inspect the returned data for any application-specific result; receiving an HTTP success response alone does not establish additional route-processing outcomes. The legacy V4 `RemoveRouteDestination` methods are unchanged.

The compiled `RouteDestinationDeletionExample.RunAsync(args)` requires a destination ID followed by the exact `--delete` argument. Set `ROUTE4ME_API_KEY` in the process environment. The example prints a fixed acknowledgment and never prints the credential, destination fields, or server error body.

To run it deliberately, replace the example project's `Main` method with:

```csharp
static async System.Threading.Tasks.Task<int> Main(string[] args)
{
    return await Route4MeSDK.Examples.RouteDestinationDeletionExample.RunAsync(args);
}
```

Invoke that program with `<destination-id> --delete`. The existing example runner is unchanged and does not execute this deletion automatically.

Contract references: [production server, bearer alternative, DELETE /{Id} and ResponseRouteAddress schema](https://github.com/route4me/route4me-json-schemas/blob/af8c169776ecf14fd9d565ba0ea411dcdae358a3/API5/route-destinations.json), [pinned deletion request](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/API_5/Windows/RouteDestinations/remove_route_destination.bat), and [captured response field names](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/API_5/Windows/RouteDestinations/remove_route_destination_RESPONSE.json). Tests use synthetic values and an in-memory transport; they do not establish live service availability. This operation addresses only the deletion row of issue #214.
