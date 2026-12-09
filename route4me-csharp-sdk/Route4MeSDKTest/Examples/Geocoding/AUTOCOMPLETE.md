# Read address autocomplete

`Route4MeManager.AutocompleteAddress(address, out error)` and `AutocompleteAddressAsync(address)` make one GET to `https://api.route4me.com/autocomplete.php` with the existing V4 `api_key` query authentication and an optional `address` query parameter. The address is encoded as one value, not interpreted as query syntax. Null omits the parameter; empty text is sent unchanged. The methods do not send a request body or change existing geocoding methods.

The result is decoded response text, with the existing SDK error string on request/read failure. It is not a typed suggestions model: the pinned Java fixture has a `results` array, the Python fixture has numeric `results`, and both include a successful plain-text reply. JSON whitespace, unknown fields and numeric text are not parsed or rewritten by these methods. Existing `ReadString` stream decoding defaults to UTF-8 and detects a byte-order mark; this preserves decoded text, not original bytes or arbitrary HTTP charset declarations. The existing transport decides HTTP success and maps failures to null plus error text. A successful HTTP response does not establish an application-level success status.

## Run the example deliberately

Provide your key through `ROUTE4ME_API_KEY` in your environment. From the repository root, pass an address query that you are authorized to send:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- autocomplete "<your address query>"
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- autocomplete "<your address query>" --async
```

`autocomplete --help` requires no key and makes no request. This exact command opts into the new example; unrelated runner behavior is unchanged. The example requires a nonblank address; `--help` and `--async` are reserved in that slot. It makes one request, with no polling or follow-up geocoding.

The example prints only the number of entries when the reply contains `status: "OK"` and a `results` array. It prints a generic unavailable message for numeric, missing, plain-text or other response shapes and for failures. That message describes the example's summary, not a claim that the server rejected the request. It does not print the input address, returned addresses, raw response, error text, request URI or key. Exit codes are 0 for a displayed count/help, 1 when the summary is unavailable, and 2 for invalid arguments or a missing key. Review response/error text carefully before logging it in your own application; the legacy authentication convention places the key in the request query.

## Contract references and offline verification

- [Java request implementation at d6f1f416](https://github.com/route4me/route4me-java-sdk/blob/d6f1f41615321e592ec421671b29ddf943330351/src/main/java/com/route4me/sdk/services/autocomplete/AutocompleteManager.java) establishes the production GET, address parameter, null omission and raw-text result.
- [Java request/response tests at the same revision](https://github.com/route4me/route4me-java-sdk/blob/d6f1f41615321e592ec421671b29ddf943330351/src/test/java/com/route4me/sdk/services/autocomplete/AutocompleteManagerTest.java) verify V4 query authentication, no body, the array response and plain-text reply.
- [Python response fixtures at 200aa4a6](https://github.com/route4me/route4me-python-sdk/blob/200aa4a649907a4799d42239f7c25a1d2e0c784a/tests/test_autocomplete.py) also cover numeric `results`, plain text and an HTTP error. They do not establish a shared typed response schema or additional named parameters.

The focused hosted workflow compiles the real runner and executes only `AutocompleteTests` against an in-memory handler with synthetic values. Its 18 required cases cover both public methods, exact query values and key isolation, null omission, raw JSON/plain text, HTTP failure, the linked example, and fail-before-request checks. No live service or credentials are used. The inherited GET stream ownership tests remain separate. This implements only the autocomplete row of #180; it makes no live availability claim or assertion about the other grouped operations.
