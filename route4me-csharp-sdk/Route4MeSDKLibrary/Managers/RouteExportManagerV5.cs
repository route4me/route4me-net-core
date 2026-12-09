using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Exports route files through the V5 route-export resource.</summary>
    /// <remarks>Reuse the manager for consecutive exports and dispose it when finished. Requests are not retried.</remarks>
    public sealed class RouteExportManagerV5 : Route4MeManagerBase, IDisposable
    {
        private readonly object _syncRoot = new object();
        private HttpClient _client;
        private bool _disposed;

        /// <summary>Creates a route export manager.</summary>
        /// <param name="apiKey">The Route4Me API key, sent only in the bearer authorization header.</param>
        public RouteExportManagerV5(string apiKey) : base(apiKey)
        {
        }

        /// <summary>Exports a route and returns the original response bytes.</summary>
        /// <param name="routeId">The raw route ID, encoded once as one path segment. Blank IDs and standalone dot segments are rejected.</param>
        /// <param name="resultResponse">Null on success; the SDK error result when validation or the request fails.</param>
        /// <param name="format">The export format requested from the service. Defaults to csv.</param>
        /// <param name="allCustomFields">Whether to include all custom fields. Defaults to true.</param>
        /// <param name="columns">The selected columns in order, including duplicates. Null omits the field; an empty array is sent explicitly.</param>
        /// <returns>The file bytes, including an empty array for an empty successful response, or null on failure.</returns>
        public byte[] ExportRoute(string routeId, out ResultResponse resultResponse, string format = "csv",
            bool allCustomFields = true, string[] columns = null)
        {
            var selectedColumns = columns == null ? null : (string[])columns.Clone();
            Func<Task<Tuple<byte[], ResultResponse>>> operation =
                () => ExportRouteAsync(routeId, format, allCustomFields, selectedColumns);
            var pending = SynchronizationContext.Current == null && TaskScheduler.Current == TaskScheduler.Default
                ? operation()
                : Task.Run(operation);
            var result = pending.GetAwaiter().GetResult();
            resultResponse = result.Item2;
            return result.Item1;
        }

        /// <summary>Asynchronously exports a route and returns the original response bytes.</summary>
        /// <param name="routeId">The raw route ID, encoded once as one path segment. Blank IDs and standalone dot segments are rejected.</param>
        /// <param name="format">The export format requested from the service. Defaults to csv.</param>
        /// <param name="allCustomFields">Whether to include all custom fields. Defaults to true.</param>
        /// <param name="columns">The selected columns in order, including duplicates. Null omits the field; an empty array is sent explicitly.</param>
        /// <param name="cancellationToken">Cancels the request and response download.</param>
        /// <returns>The original bytes and a null error, or null bytes and an SDK error result.</returns>
        /// <remarks>Columns are serialized before the first await. No filename or error-body schema is assumed.</remarks>
        public async Task<Tuple<byte[], ResultResponse>> ExportRouteAsync(string routeId, string format = "csv",
            bool allCustomFields = true, string[] columns = null, CancellationToken cancellationToken = default)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(routeId) || routeId == "." || routeId == "..")
                    return Failure("A route ID other than a dot segment is required.");
                if (string.IsNullOrWhiteSpace(format))
                    return Failure("An export format is required.");
                if (string.IsNullOrWhiteSpace(ApiKey))
                    return Failure("A Route4Me API key is required.");

                cancellationToken.ThrowIfCancellationRequested();
                var endpoint = R4MEInfrastructureSettingsV5.RouteExport.Replace("{routeId}", Uri.EscapeDataString(routeId));
                var body = new JObject
                {
                    ["format"] = format,
                    ["all_custom_fields"] = allCustomFields
                };
                if (columns != null) body["columns"] = new JArray(columns);

                using (var request = new HttpRequestMessage(HttpMethod.Post, endpoint))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiKey);
                    request.Headers.Accept.ParseAdd("application/json, */*;q=0.8");
                    request.Content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json");

                    // Buffered completion keeps the configured HttpClient timeout and cancellation
                    // active until all response bytes have arrived.
                    using (var response = await GetClient().SendAsync(request, cancellationToken).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode)
                        {
                            var code = (int)response.StatusCode;
                            return Failure("Route export request failed (HTTP " + code.ToString(CultureInfo.InvariantCulture) + ").", code);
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
                return Failure("Route export request was canceled or timed out.");
            }
            catch (Exception)
            {
                return Failure("Route export request failed.");
            }
        }

        private HttpClient GetClient()
        {
            lock (_syncRoot)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(RouteExportManagerV5));
                if (_client != null) return _client;

                var handler = Route4MeConfig.HttpMessageHandlerFactory?.Invoke() ?? new HttpClientHandler();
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

        /// <summary>Releases the manager's HTTP client and its transport handler.</summary>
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