using System.IO;
using System.Threading.Tasks;

namespace Route4MeSDKLibrary.Managers
{
    // Selects a byte-preserving reader only for the tracking-history file endpoint.
    internal sealed class TrackingHistoryFileResponse
    {
        internal byte[] Content { get; private set; }

        internal static TrackingHistoryFileResponse Read(Stream stream)
        {
            using (var content = new MemoryStream())
            {
                stream.CopyTo(content);
                return new TrackingHistoryFileResponse { Content = content.ToArray() };
            }
        }

        internal static async Task<TrackingHistoryFileResponse> ReadAsync(Stream stream)
        {
            using (var content = new MemoryStream())
            {
                await stream.CopyToAsync(content).ConfigureAwait(false);
                return new TrackingHistoryFileResponse { Content = content.ToArray() };
            }
        }
    }
}