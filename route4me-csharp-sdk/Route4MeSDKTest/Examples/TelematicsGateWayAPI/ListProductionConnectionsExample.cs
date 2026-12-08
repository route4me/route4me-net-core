using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKTest.Examples.Telematics
{
    public static class ListProductionConnectionsExample
    {
        /// <summary>Print the number of connections on the requested page.</summary>
        public static async Task RunAsync(string apiKey, TextWriter output, long? page = null, int? perPage = null,
            CancellationToken cancellationToken = default)
        {
            using (var manager = new TelematicsConnectionListManagerV5(apiKey))
            {
                var connections = await manager.ListConnectionsAsync(page, perPage, cancellationToken);
                output.WriteLine(connections.Length);
            }
        }
    }
}
