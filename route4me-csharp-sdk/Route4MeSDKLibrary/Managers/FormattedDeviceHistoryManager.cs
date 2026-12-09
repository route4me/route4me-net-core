using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads the original response bytes from the V4 device-location history resource.</summary>
    /// <remarks>Reuse this manager for consecutive reads and dispose it when finished. Requests are not retried.</remarks>
    public sealed class FormattedDeviceHistoryManager : Route4MeManagerBase, IDisposable
    {
        private static readonly HashSet<string> Formats = new HashSet<string>(StringComparer.Ordinal)
        {
            "json", "xml", "csv", "txt"
        };

        private static readonly HashSet<string> Periods = new HashSet<string>(StringComparer.Ordinal)
        {
            "today", "yesterday", "thismonth", "7days", "14days", "30days", "60days", "90days", "all_time", "custom"
        };

        private readonly object _syncRoot = new object();
        private HttpClient _client;
        private bool _disposed;

        /// <summary>Creates a formatted device-history reader.</summary>
        /// <param name="apiKey">The Route4Me API key, sent only in the bearer authorization header.</param>
        public FormattedDeviceHistoryManager(string apiKey) : base(apiKey)
        {
        }

        /// <summary>Reads device-location history without decoding or modifying its response bytes.</summary>
        /// <param name="parameters">
        /// RouteId is required. Format accepts json, xml, csv or txt; null omits it and leaves the service's XML default.
        /// TimePeriod accepts today, yesterday, thismonth, 7days, 14days, 30days, 60days, 90days, all_time or custom.
        /// A custom period requires both StartDate and EndDate as ordered Unix timestamps; other periods must omit dates.
        /// LastPosition is optional, including explicit false. Null optional fields are omitted.
        /// </param>
        /// <param name="resultResponse">Null on HTTP success; the SDK error result when validation or the request fails.</param>
        /// <returns>The exact response bytes, including an empty array for an empty successful response, or null on failure.</returns>
        /// <remarks>
        /// Only the six documented fields above are read. Other GPS properties and custom query entries are not sent.
        /// Caller-owned parameters are not changed and are copied before any asynchronous work.
        /// </remarks>
        public byte[] GetDeviceLocationHistory(GPSParameters parameters, out ResultResponse resultResponse)
        {
            var snapshot = Snapshot(parameters);
            Func<Task<Tuple<byte[], ResultResponse>>> operation = () => ReadAsync(snapshot, CancellationToken.None);
            var pending = SynchronizationContext.Current == null && TaskScheduler.Current == TaskScheduler.Default
                ? operation()
                : Task.Run(operation);
            var result = pending.GetAwaiter().GetResult();
            resultResponse = result.Item2;
            return result.Item1;
        }

        /// <summary>Asynchronously reads device-location history without decoding or modifying its response bytes.</summary>
        /// <param name="parameters">
        /// RouteId is required. Format accepts json, xml, csv or txt; null omits it and leaves the service's XML default.
        /// TimePeriod accepts today, yesterday, thismonth, 7days, 14days, 30days, 60days, 90days, all_time or custom.
        /// A custom period requires both StartDate and EndDate as ordered Unix timestamps; other periods must omit dates.
        /// LastPosition is optional, including explicit false. Null optional fields are omitted.
        /// </param>
        /// <param name="cancellationToken">Cancels the request and response download.</param>
        /// <returns>The exact bytes and a null error on HTTP success, or null bytes and an SDK error result.</returns>
        /// <remarks>
        /// Only the six documented fields above are copied, before this method returns its task.
        /// Other GPS properties and custom query entries are not sent. No response format or error-body schema is inferred.
        /// </remarks>
        public Task<Tuple<byte[], ResultResponse>> GetDeviceLocationHistoryAsync(GPSParameters parameters,
            CancellationToken cancellationToken = default)
        {
            return ReadAsync(Snapshot(parameters), cancellationToken);
        }

        private static GPSParameters Snapshot(GPSParameters parameters)
        {
            return parameters == null ? null : new GPSParameters
            {
                RouteId = parameters.RouteId,
                Format = parameters.Format,
                LastPosition = parameters.LastPosition,
                TimePeriod = parameters.TimePeriod,
                StartDate = parameters.StartDate,
                EndDate = parameters.EndDate
            };
        }

        private async Task<Tuple<byte[], ResultResponse>> ReadAsync(GPSParameters parameters, CancellationToken cancellationToken)
        {
            try
            {
                if (parameters == null)
                    return Failure("Device history parameters are required.");
                if (string.IsNullOrWhiteSpace(parameters.RouteId))
                    return Failure("A route ID is required.");
                if (parameters.Format != null && !Formats.Contains(parameters.Format))
                    return Failure("Format must be json, xml, csv or txt.");
                if (parameters.TimePeriod != null && !Periods.Contains(parameters.TimePeriod))
                    return Failure("A supported time period is required when specified.");
                if (parameters.TimePeriod == "custom")
                {
                    if (!parameters.StartDate.HasValue || !parameters.EndDate.HasValue ||
                        parameters.StartDate.Value > parameters.EndDate.Value)
                        return Failure("Custom periods require ordered start and end timestamps.");
                }
                else if (parameters.StartDate.HasValue || parameters.EndDate.HasValue)
                {
                    return Failure("Date bounds require a custom time period.");
                }
                if (string.IsNullOrWhiteSpace(ApiKey))
                    return Failure("A Route4Me API key is required.");

                cancellationToken.ThrowIfCancellationRequested();
                var query = new List<string> { "route_id=" + Uri.EscapeDataString(parameters.RouteId) };
                if (parameters.Format != null)
                    query.Add("format=" + Uri.EscapeDataString(parameters.Format));
                if (parameters.LastPosition.HasValue)
                    query.Add("last_position=" + (parameters.LastPosition.Value ? "1" : "0"));
                if (parameters.TimePeriod != null)
                    query.Add("time_period=" + Uri.EscapeDataString(parameters.TimePeriod));
                if (parameters.StartDate.HasValue)
                    query.Add("start_date=" + parameters.StartDate.Value.ToString(CultureInfo.InvariantCulture));
                if (parameters.EndDate.HasValue)
                    query.Add("end_date=" + parameters.EndDate.Value.ToString(CultureInfo.InvariantCulture));

                using (var request = new HttpRequestMessage(HttpMethod.Get,
                    R4MEInfrastructureSettings.DeviceLocation + "?" + string.Join("&", query)))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiKey);
                    request.Headers.Accept.ParseAdd("*/*");

                    // Buffered completion keeps the configured timeout and cancellation active
                    // until the full response has arrived, including non-JSON formats.
                    using (var response = await GetClient().SendAsync(request, cancellationToken).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode)
                        {
                            var code = (int)response.StatusCode;
                            return Failure("Device history request failed (HTTP " +
                                code.ToString(CultureInfo.InvariantCulture) + ").", code);
                        }

                        var bytes = response.Content == null
                            ? Array.Empty<byte>()
                            : await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        return Tuple.Create(bytes, (ResultResponse)null);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return Failure("Device history request was canceled or timed out.");
            }
            catch (Exception)
            {
                return Failure("Device history request failed.");
            }
        }

        private HttpClient GetClient()
        {
            lock (_syncRoot)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(FormattedDeviceHistoryManager));
                if (_client != null) return _client;

                var handler = Route4MeConfig.HttpMessageHandlerFactory?.Invoke() ??
                    new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };
                try
                {
                    var transport = handler;
                    while (transport is DelegatingHandler wrapper && wrapper.InnerHandler != null)
                        transport = wrapper.InnerHandler;

                    // Also supports SocketsHttpHandler without changing the netstandard2.0 target.
                    transport.GetType().GetProperty("AllowAutoRedirect")?.SetValue(transport, false);
                    transport.GetType().GetProperty("UseCookies")?.SetValue(transport, false);
                    _client = new HttpClient(handler) { Timeout = Route4MeConfig.HttpTimeout };
                    return _client;
                }
                catch
                {
                    handler.Dispose();
                    throw;
                }
            }
        }

        private static Tuple<byte[], ResultResponse> Failure(string message, int code = 0)
        {
            return Tuple.Create((byte[])null, new ResultResponse
            {
                Status = false,
                Code = code,
                Messages = new Dictionary<string, string[]> { { "Error", new[] { message } } }
            });
        }

        /// <summary>Releases the manager's HTTP client and transport handler.</summary>
        public void Dispose()
        {
            HttpClient client;
            lock (_syncRoot)
            {
                if (_disposed) return;
                _disposed = true;
                client = _client;
                _client = null;
            }
            client?.Dispose();
        }
    }
}