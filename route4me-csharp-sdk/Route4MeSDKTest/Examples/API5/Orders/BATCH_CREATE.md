# Batch-create orders

This focused example calls the existing `OrderManagerV5.BatchCreateOrders` or `BatchCreateOrdersAsync`. It does not change SDK serialization or create setup records. Set `ROUTE4ME_API_KEY` in the environment, prepare a local JSON file containing only orders you intend to create, and invoke the exact command:

```text
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- orders-batch-create <request.json> --create
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- orders-batch-create <request.json> --create --async
dotnet run --project route4me-csharp-sdk/Route4MeSDKTest -- orders-batch-create --help
```

The example dispatches before the existing runner. No other example runs for this command. `--create` is mandatory; `--async` selects the C# asynchronous method and does not choose how the server processes orders. Help does not need a key or make a request. Exit codes are 0 for an acknowledgment/help, 1 when acknowledgment is unavailable, and 2 for invalid input.

The current SDK sends `POST /modules/api/v5.0/orders-platform/batch-create` with a JSON `data` array and bearer authentication. The [pinned PHP operation](https://github.com/route4me/route4me-php-sdk/blob/cae844c1b64852447acc6c50fe08b0c09ab909b6/src/Route4Me/V5/Orders/Orders.php#L397) uses the same resource, method and array shape and reads the returned `status` field. The SDK's public response also exposes `async`. No alternate endpoint or live availability is asserted.

The hosted request capture shows that this serializer path emits member/status defaults and omits null `order_id` and `order_uuid`. Include the intended values explicitly. For example, replace the illustrative member ID, addresses, aliases and status choices below with your intended new records. The example does not infer the meaning of a zero member ID or choose statuses for you:

```json
{
  "data": [
    {
      "member_id": 12345,
      "address_1": "Your first intended address",
      "address_alias": "Your first order alias",
      "is_validated": false,
      "is_pending": false,
      "is_accepted": false,
      "is_started": false,
      "is_completed": false,
      "last_status": 0
    },
    {
      "member_id": 12345,
      "address_1": "Your second intended address",
      "address_alias": "Your second order alias",
      "is_validated": false,
      "is_pending": false,
      "is_accepted": false,
      "is_started": false,
      "is_completed": false,
      "last_status": 0
    }
  ]
}
```

The example requires a nonempty array, address and alias for each order, and no assigned IDs. It compares your JSON with the SDK's actual serialization before sending; it rejects silently added defaults, dropped/unknown fields, changed types, duplicate JSON members and trailing content. This is a request-intent check, not complete service validation. Optional order fields are accepted only when the typed model preserves them. Do not put credentials in the JSON. The example rejects `organization_api_key` because that request property would put a credential in the query.

Output contains only the submitted order count and returned asynchronous-processing flag. A true `status` is an acknowledgment, not proof that every order exists or that queued work completed. A 202 response with no typed acknowledgment, including one with a Location header, prints an unavailable result; the unchanged public pair does not expose the transport's job ID. It does not poll, retry the entire example, print record data, or delete any orders. Running the command again may create duplicates.

Hosted tests use synthetic responses and an in-memory handler, with no live account calls. This example depends on the existing #373/#332 transport corrections; after those merge, retarget and recheck its PR against master. The remaining batch-update-orders example in #237 is separate.
