# Comparing supplied vendor features

The existing `Route4MeExamples.VendorsComparison()` example calls
`SearchTelematicsVendors` with `Vendors = "55,56,57"`. It prints each returned
vendor's name and supplied feature names/groups. Change that list in the example
to compare other vendor IDs. The request remains a GET to
`https://telematics.route4me.com/api/vendors.php` with the existing `vendors` query
parameter and the example's configured API key. This change introduces no new
authentication behavior or request method.

Applications can also read the supplied features through the existing methods:

```csharp
var parameters = new TelematicsVendorParameters { Vendors = "55,56,57" };
var result = await manager.SearchTelematicsVendorsAsync(parameters);
if (string.IsNullOrEmpty(result.Item2) && result.Item1?.Vendors != null)
{
    foreach (var vendor in result.Item1.Vendors)
    {
        if (vendor?.Features == null) continue;
        foreach (var feature in vendor.Features)
        {
            if (feature != null) Console.WriteLine(feature.Name);
        }
    }
}
```

`TelematicsVendors.Features` uses the existing `TelematicsVendorFeature` model:
`ID`, `Name`, `Slug` and `FeatureGroup` map to `id`, `name`, `slug` and
`feature_group`. The synchronous search and both catalog-list methods use the
same item model. Existing methods and return types are unchanged.

Omitted or JSON-null `features` means feature data was not supplied. An empty
array means no feature entries were returned; it does not establish that the
vendor has no capabilities. The example distinguishes these cases and does not
rank vendors, infer unsupported features or print request/error diagnostics that
could contain credentials. Null vendor or feature entries are also handled.

The wire names and array shape follow the pinned Java
[vendor model](https://github.com/route4me/route4me-java-sdk/blob/40e714958b7eddff351ec92de58939f24fb47974/src/main/java/com/route4me/sdk/services/telematics/TelematicsVendorInfo.java),
[feature model](https://github.com/route4me/route4me-java-sdk/blob/40e714958b7eddff351ec92de58939f24fb47974/src/main/java/com/route4me/sdk/services/telematics/TelematicsVendorFeatures.java)
and [comparison method](https://github.com/route4me/route4me-java-sdk/blob/40e714958b7eddff351ec92de58939f24fb47974/src/main/java/com/route4me/sdk/services/telematics/TelematicsManager.java#L174).
The pinned cURL [catalog response](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/Linux/Telematics/get_vendors_RESPONSE.json)
omits features, which remains supported. Feature entries with additional unknown
members are supported; non-array feature values are not part of this typed contract.

Hosted tests use only in-memory responses and do not establish current live
service acceptance. This addresses the comparison-data row of #227 only.
Connection listing remains tracked by #251/#291; the OA `/api/v1/vendors`
operation is separate.
