using System;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.QueryTypes.V5.TrackingHistory;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Exports tracking-history files through the V5 API.</summary>
    public class TrackingHistoryManagerV5 : Route4MeManagerBase
    {
        public TrackingHistoryManagerV5(string apiKey) : base(apiKey)
        {
        }

        public TrackingHistoryManagerV5(string apiKey, ILogger logger) : base(apiKey, logger)
        {
        }

        /// <summary>Returns the export file bytes without decoding or rewriting the file.</summary>
        /// <param name="parameters">Optional filters. Null omits all filters.</param>
        /// <param name="resultResponse">The existing SDK transport/read error, if any.</param>
        /// <returns>File bytes, including an empty array for an empty file; null on failure.</returns>
        public byte[] ExportTrackingHistory(TrackingHistoryExportQuery parameters, out ResultResponse resultResponse)
        {
            var result = GetJsonObjectFromAPI<TrackingHistoryFileResponse>(
                (parameters ?? new TrackingHistoryExportQuery()).ToQueryParameters(),
                R4MEInfrastructureSettingsV5.TrackingHistoryExport,
                HttpMethodType.Get,
                out resultResponse);
            return result?.Content;
        }

        /// <summary>Returns the export file bytes asynchronously without decoding or rewriting the file.</summary>
        /// <param name="parameters">Optional filters. Null omits all filters.</param>
        /// <returns>File bytes and the existing SDK error; an empty file is an empty byte array.</returns>
        public async Task<Tuple<byte[], ResultResponse>> ExportTrackingHistoryAsync(TrackingHistoryExportQuery parameters)
        {
            var result = await GetJsonObjectFromAPIAsync<TrackingHistoryFileResponse>(
                (parameters ?? new TrackingHistoryExportQuery()).ToQueryParameters(),
                R4MEInfrastructureSettingsV5.TrackingHistoryExport,
                HttpMethodType.Get).ConfigureAwait(false);
            return Tuple.Create(result.Item1?.Content, result.Item2);
        }
    }
}