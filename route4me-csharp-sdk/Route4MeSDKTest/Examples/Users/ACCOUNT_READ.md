# Read member capabilities or the account profile

Set `ROUTE4ME_API_KEY` through your usual secret-management mechanism. From the repository root, select one read:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- account-read capabilities
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- account-read capabilities --async
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- account-read profile
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest/Route4MeSDKTest.csproj -- account-read profile --async
```

Each command makes one GET for the supplied key's account context. It does not choose another member, modify permissions, create users, or update account settings. `account-read --help` requires no key and sends no request. Other arguments retain the existing example runner's behavior.

| Command | Existing SDK methods | Current request |
| --- | --- | --- |
| `capabilities` | `Route4MeManager.GetMemberCapabilities` / `GetMemberCapabilitiesAsync` | GET `https://api.route4me.com/api/member/capabilities.php` |
| `profile` | `AccountProfileManagerV5.GetAccountProfile` / `GetAccountProfileAsync` | GET `https://wh.route4me.com/modules/api/v5.0/profile-api` |

Capabilities output contains only counts of returned/enabled feature flags, travel modes, and licensed modules. Missing collections are reported as `not returned`, distinct from empty collections with count zero. Profile output indicates whether member identifiers and preferred units were returned, without printing their values. Neither command prints names, email addresses, API keys, module names, feature names, request URLs, or raw response/error data. A nonnull typed object may omit optional fields; the output reports their absence instead of inferring values.

Exit codes are `0` for a nonnull typed response, `1` for a failed or unreadable response, and `2` for invalid arguments or a missing API key.

## Remaining preferred-unit and endpoint questions

#243 also lists a preferred-unit operation. The existing `GetAccountPreferredUnit` methods are obsolete. They first read the account profile, then use `RootMemberId` to read the owner through the legacy user endpoint and return that user's `PreferredUnits`. They do not call `/account/preferred-unit`, and they dereference failed/null responses while discarding the second request's error. The profile's own `PreferredUnits` field has not been established as equivalent to the owner's preference. This example therefore exposes no preferred-unit lookup and leaves that operation open.

The profile method uses `/modules/api/v5.0/profile-api`, not the issue's `/api/v5.0/account/profile` path; equivalence remains unverified. Existing fixes #303 (commercial-capability interpretation) and #317 (account member-ID alias) are not duplicated. Hosted validation builds the runner without executing it and invokes only these reads through an in-memory HTTP handler, without live service calls or credentials.
