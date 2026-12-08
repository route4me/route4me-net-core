using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    public sealed partial class Route4MeExamples
    {
        /// <summary>List detected routes and print the detail rows for the first available internal route ID.</summary>
        public static async Task ShowDetectedRoutesAsync(string operationalAssessmentApiKey, long memberId,
            long timestampFrom, long timestampTo, TextWriter output, CancellationToken cancellationToken = default)
        {
            using (var manager = new DetectedRouteManager(operationalAssessmentApiKey))
            {
                var list = await manager.GetDetectedRoutesAsync(memberId, timestampFrom, timestampTo, cancellationToken);
                if (list.Data == null) return;
                foreach (var route in list.Data)
                {
                    if (string.IsNullOrWhiteSpace(route?.InternalRouteId)) continue;
                    var detail = await manager.GetDetectedRouteAsync(memberId, route.InternalRouteId,
                        cancellationToken: cancellationToken);
                    if (detail.Data != null)
                    {
                        foreach (var match in detail.Data)
                            output.WriteLine($"{match?.InternalRouteId} {match?.RouteName}");
                    }
                    break;
                }
            }
        }
    }
}
