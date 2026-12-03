using System.Collections.Generic;
using System.IO;

using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    // Endpoint-only aliases; standalone public model serialization remains unchanged.
    internal sealed class VehicleLocationReadResponse
    {
        private static readonly IReadOnlyDictionary<string, string> Aliases = new Dictionary<string, string>
        {
            { "vehicle_id", nameof(VehicleLocationItem.VehicleId) },
            { "activity_timestamp", nameof(VehicleLocationItem.ActivityTimestamp) },
            { "lat", nameof(VehicleLocationItem.Latitude) },
            { "lng", nameof(VehicleLocationItem.Longitude) }
        };

        private VehicleLocationItem[] Data { get; set; }

        internal VehicleLocationResponse ToResponse() => VehicleLocationResponse.FromLocationData(Data);

        internal static VehicleLocationReadResponse Read(Stream stream)
        {
            return VehiclePointResponseReader.Read<VehicleLocationItem, VehicleLocationReadResponse>(
                stream, Aliases, data => new VehicleLocationReadResponse { Data = data }, "vehicle location");
        }
    }
}