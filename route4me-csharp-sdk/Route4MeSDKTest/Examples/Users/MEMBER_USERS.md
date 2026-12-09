# List member users

Run this example with `ROUTE4ME_API_KEY` set in your environment. Supply the page size and the number of users to skip. The example prints the number of entries in that page.

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- member-users 25 0
```

`Route4MeManager.GetMemberUsers` and `GetMemberUsersAsync` read `GET /api/member/view_users.php` with `limit` and `offset`. The methods return decoded response text. Callers can choose how to read account-specific values, including precise numbers and strings that resemble dates. The example checks that the response is a JSON array before counting its entries. The separate legacy `GetUsers` methods use `/api.v4/user.php` and return a `results` envelope. V5 team member methods are also available.

The Java client requests both pagination fields and decodes an array. The Python client calls the same endpoint. [Java member list](https://github.com/route4me/route4me-java-sdk/blob/40e714958b7eddff351ec92de58939f24fb47974/src/main/java/com/route4me/sdk/services/users/UsersManager.java#L45) · [Python endpoint](https://github.com/route4me/route4me-python-sdk/blob/ba72e2f1bc3a0e63f921b3ab6212cccac027b6fc/route4me/api_endpoints.py)
