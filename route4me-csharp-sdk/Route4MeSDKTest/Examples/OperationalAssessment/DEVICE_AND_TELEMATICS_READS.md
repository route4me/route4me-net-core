# Operational Assessment device and telematics reads

Use an Operational Assessment API key. The manager sends one request per call. Its seven GET operations and two multipart draw operations accept cancellation through their Async methods. The list and detail calls return the full JSON envelope, including metadata. Device tracks return a top-level array. IDs and search text are supplied unescaped.

```csharp
using Route4MeSDKLibrary.DataTypes;
using Route4MeSDKLibrary.Managers;

using (var oa = new OperationalAssessmentDeviceManager(oaApiKey))
{
    var filters = new OperationalAssessmentDeviceListFilters { Limit = 25, Offset = 0 };
    var allDevices = await oa.ListUserMemberDevicesAsync(filters);
    var memberDevices = await oa.ListMemberDevicesAsync(memberId, filters);
    var device = await oa.GetUserMemberDeviceAsync(deviceId);
    var track = await oa.GetMemberDeviceTrackAsync(deviceId);
    var stop = await oa.GetMemberDeviceStopAsync(deviceId, stopTimestamp);

    var connections = await oa.ListTelematicsConnectionsAsync(offset: 0, limit: 25);
    var connection = await oa.GetParticipantTelematicsConnectionAsync(participantId, connectionId);
    var connectionPage = await oa.DrawTelematicsConnectionsAsync(start: 0, length: 25, draw: 1);
    var participantPage = await oa.DrawParticipantsPlainAsync(start: 0, length: 25, draw: 1);
}
```

Device list queries accept optional search, offset, limit, and timestamp bounds. The all-member device list also accepts a member ID. A device detail query accepts offset and timestamp bounds. Use the original device stop timestamp string in the stop path. The two draw methods send `start`, `length` and `draw` as multipart fields. [Published device requests](https://github.com/route4me/route4me-curl/tree/c96af7da7f3fbd11b71b84e172c10e32401d619c/Linux/Route4Me%20OA/Devices) and [published participant and connection requests](https://github.com/route4me/route4me-curl/tree/c96af7da7f3fbd11b71b84e172c10e32401d619c/Linux/Route4Me%20OA/Participants).
