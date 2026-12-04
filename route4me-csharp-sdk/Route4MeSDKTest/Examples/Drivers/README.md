# Read drivers without displaying personal data

`Route4MeManager.GetDrivers(out string errorString)` and `GetDriversAsync()` send GET `https://api.route4me.com/api/drivers/view_drivers.php` through the existing legacy SDK transport. They send no body or optional filters. This endpoint uses the existing V4 `api_key` query authentication, not an inferred bearer/header alternative. Never log a request URI or unreviewed SDK error text.

## Runnable example

Set `ROUTE4ME_API_KEY` securely in the environment. From the repository root:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- drivers
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- drivers --async
```

`drivers --help` requires no credentials and sends no request. Only this exact command is dispatched before the existing runner; other runner arguments keep their original behavior. Unknown options and missing credentials fail before transport. Each invocation performs one read; it creates or changes nothing.

For a JSON array, output is only `Returned driver entries: N`. This counts array positions, including null entries; it does not validate driver records or establish that a server response is a complete account roster. An empty array prints zero. An object, JSON null, empty/non-JSON response or request failure prints only `Driver summary unavailable.` A different successful response shape remains available through the SDK's raw-text methods; the example does not guess a collection property or print personal fields, raw responses, errors, keys or request URIs.

Exit codes: zero for a displayed count/help, one for an unavailable summary, two for invalid input or missing credentials. The count-only example is compiled into both the real runner and the in-memory test fixture.

## Response and compatibility contract

These additive methods return the successful response decoded as a string, without JSON parsing or normalization. Arrays, objects, literal `null`, non-JSON, whitespace and empty strings are preserved as text. A successful JSON literal `null` is the string `"null"`, not a missing response. Timestamp-looking strings, numeric spelling and unknown members are not converted or discarded.

This is decoded text, not exact response bytes. The existing raw helper uses `StreamReader` with its default UTF-8 decoding and BOM detection; it does not select an encoding from the HTTP Content-Type charset. A BOM is consumed. Invalid encodings follow that existing reader's behavior. The asynchronous method uses the same existing raw-string GET path, including its synchronous body-reading helper; no transport algorithm is changed here.

Request/read failures preserve the SDK convention: a null result and nonempty error string (the asynchronous tuple has result then error). Successful reads have an empty error string. Error text may contain diagnostics and must not be printed unredacted. No typed driver schema, status enum, pagination field or response-envelope guarantee is invented. Existing public signatures and models remain unchanged.

## Pinned public evidence

The exact method/path/authentication is supported by the current official clients:

- Python [`drivers.py`](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/drivers.py), [`test_drivers.py`](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/tests/test_drivers.py), [`api.py`](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/route4me/api.py), and [`get_drivers.py`](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/examples/drivers/get_drivers.py) show the V4 request and a synthetic array response. Python accepts decoded JSON or non-JSON bytes.
- Java [`DriversManager.java`](https://github.com/route4me/route4me-java-sdk/blob/d6f1f41615321e592ec421671b29ddf943330351/src/main/java/com/route4me/sdk/services/drivers/DriversManager.java), [`DriversManagerTest.java`](https://github.com/route4me/route4me-java-sdk/blob/d6f1f41615321e592ec421671b29ddf943330351/src/test/java/com/route4me/sdk/services/drivers/DriversManagerTest.java), and [`GetDrivers.java`](https://github.com/route4me/route4me-java-sdk/blob/d6f1f41615321e592ec421671b29ddf943330351/src/examples/java/com/route4me/sdk/examples/drivers/GetDrivers.java) explicitly retain raw text because no full answer schema is documented. The fixture verifies a bare array, query authentication, no body and HTTP failure handling.

The .NET choice follows Java's response representation while retaining .NET's established decoding/error conventions. This is the exact operation listed in #197, separate from V5 team filtering and driver reviews. Primary client sources establish a contract, not a live-service availability check.

Hosted verification uses only synthetic in-memory transport, never real keys or product calls. It covers both public methods, four content implementations, text/encoding/unknown shapes, HTTP/transport/read failures, stream closure and exact example output. This branch depends on #268's legacy GET stream cleanup and must be retargeted/retested on master after that dependency merges, then complete ordinary review.
