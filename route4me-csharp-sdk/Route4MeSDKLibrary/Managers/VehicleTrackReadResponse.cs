using System.Collections.Generic;
using System.IO;

using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    // Endpoint-only wire reader; public model serialization contracts remain unchanged.
    internal sealed class VehicleTrackReadResponse
    {
        private static readonly IReadOnlyDictionary<string, string> Aliases = new Dictionary<string, string>
        {
            { "vehicle_id", nameof(VehicleTrackItem.VehicleId) },
            { "member_id", nameof(VehicleTrackItem.MemberId) },
            { "lat", nameof(VehicleTrackItem.Latitude) },
            { "lng", nameof(VehicleTrackItem.Longitude) },
            { "altitude", nameof(VehicleTrackItem.Altitude) },
            { "speed", nameof(VehicleTrackItem.Speed) },
            { "timestamp", nameof(VehicleTrackItem.Timestamp) }
        };

        private VehicleTrackItem[] Data { get; set; }

        internal VehicleTrackResponse ToResponse() => VehicleTrackResponse.FromTrackData(Data);

        internal static VehicleTrackReadResponse Read(Stream stream)
        {
            return VehiclePointResponseReader.Read<VehicleTrackItem, VehicleTrackReadResponse>(stream, Aliases,
                data => new VehicleTrackReadResponse { Data = data }, "vehicle track");
        }
    }
}