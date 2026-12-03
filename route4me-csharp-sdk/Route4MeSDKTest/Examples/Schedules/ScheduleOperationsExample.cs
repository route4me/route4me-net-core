using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.Schedules;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Schedules;

namespace Route4MeSDK.Examples
{
    /// <summary>
    /// Runs individual recurring-route schedule operations with explicit caller inputs.
    /// </summary>
    public static class ScheduleOperationsExample
    {
        /// <summary>
        /// Runs the opt-in schedules command using ROUTE4ME_API_KEY.
        /// </summary>
        /// <param name="args">Command, operation, its inputs, and optional trailing --async for list operations.</param>
        /// <returns>Zero on success, one on request failure, or two for invalid input or missing credentials.</returns>
        public static int Run(string[] args)
        {
            return RunAsync(args).GetAwaiter().GetResult();
        }

        private static async Task<int> RunAsync(string[] args)
        {
            if (args.Length == 2 && args[0] == "schedules" && args[1] == "--help")
            {
                PrintUsage();
                return 0;
            }

            bool useAsync = args.Length > 0 && args[args.Length - 1] == "--async";
            int count = args.Length - (useAsync ? 1 : 0);
            if (count < 2 || args[0] != "schedules") return InvalidInput();
            for (int i = 1; i < count; i++)
            {
                if (string.IsNullOrWhiteSpace(args[i]) || args[i] == "--help" || args[i] == "--async")
                    return InvalidInput();
            }

            string operation = args[1];
            var pagination = new SchedulesParametersPaginated { WithPagination = true };
            if (operation == "list")
            {
                if (count != 2 && count != 4) return InvalidInput();
                if (count == 4)
                {
                    if (!int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out int page) || page < 1 ||
                        !int.TryParse(args[3], NumberStyles.None, CultureInfo.InvariantCulture, out int perPage) || perPage < 1)
                        return InvalidInput();
                    pagination.Page = page;
                    pagination.PerPage = perPage;
                }
            }
            else if (operation == "update" || operation == "update-route")
            {
                if (count != 4) return InvalidInput();
            }
            else if (operation != "delete-items" || count != 3)
            {
                return InvalidInput();
            }
            if (operation != "list" && (useAsync || !IsUsableId(args[2]))) return InvalidInput();

            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before running a schedule operation.");
                return 2;
            }

            var manager = new SchedulesManagerV5(apiKey);
            if (operation == "list")
                return await ListRoutes(manager, count == 4 ? pagination : null, useAsync).ConfigureAwait(false);

            // The SDK appends this argument to the path. Keep the supplied ID in one path segment.
            string id = Uri.EscapeDataString(args[2]);
            if (operation == "delete-items")
                return DeleteItems(manager, id);

            try
            {
                var settings = new JsonSerializerSettings
                {
                    DateParseHandling = DateParseHandling.None,
                    MissingMemberHandling = MissingMemberHandling.Error
                };
                JObject payload;
                using (var input = File.OpenText(args[3]))
                using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                {
                    payload = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                    if (reader.Read()) return InvalidPayload();
                }
                if (payload == null || !payload.HasValues) return InvalidPayload();
                var serializer = JsonSerializer.Create(settings);
                if (operation == "update")
                {
                    var schedule = payload.ToObject<Schedule>(serializer);
                    // The ID belongs in the path. A fresh body also avoids consuming a fetched object.
                    if (schedule.ScheduleUid != null || payload.Property("schedule_uid") != null) return InvalidPayload();
                    if (!MatchesWirePayload(payload, schedule)) return InvalidPayload();
                    return UpdateSchedule(manager, id, schedule);
                }

                var routeSchedule = payload.ToObject<RouteSchedule>(serializer);
                if (routeSchedule.RouteId != null && routeSchedule.RouteId != args[2]) return InvalidPayload();
                if (!MatchesWirePayload(payload, routeSchedule)) return InvalidPayload();
                return UpdateRoute(manager, id, routeSchedule);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                          error is JsonException || error is ArgumentException || error is NotSupportedException)
            {
                return InvalidPayload();
            }
        }

        private static bool IsUsableId(string id)
        {
            if (id.StartsWith("--", StringComparison.Ordinal)) return false;
            foreach (var segment in id.Split('/', '\\'))
            {
                if (segment == "." || segment == "..") return false;
            }
            return true;
        }

        private static bool MatchesWirePayload(JObject payload, object request)
        {
            // Use the same serializer overload as the manager's update path. Reject dropped or coerced values.
            var wire = JsonConvert.DeserializeObject<JObject>(R4MeUtils.SerializeObjectToJson(request, (string[])null),
                new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
            return JToken.DeepEquals(payload, wire);
        }

        private static int UpdateSchedule(SchedulesManagerV5 manager, string id, Schedule payload)
        {
            var response = manager.UpdateSchedule(id, payload, out var error);
            if (response?.Data == null || error != null) return RequestFailed();
            Console.WriteLine($"Received {response.Data.Length} schedules.");
            foreach (var schedule in response.Data)
            {
                if (schedule != null) Console.WriteLine($"{schedule.ScheduleUid}: {schedule.Name}");
            }
            return 0;
        }

        private static int UpdateRoute(SchedulesManagerV5 manager, string id, RouteSchedule payload)
        {
            var response = manager.UpdateRouteSchedule(id, payload, out var error);
            return PrintRoutes(response, error);
        }

        private static int DeleteItems(SchedulesManagerV5 manager, string id)
        {
            var response = manager.DeleteRouteScheduleItems(id, out var error);
            if (response?.Status != true || error != null) return RequestFailed();
            Console.WriteLine("The API acknowledged the route schedule item deletion request.");
            return 0;
        }

        private static async Task<int> ListRoutes(SchedulesManagerV5 manager, SchedulesParametersPaginated pagination, bool useAsync)
        {
            RouteScheduleList response;
            ResultResponse error;
            if (pagination == null)
            {
                if (useAsync)
                {
                    var result = await manager.GetRouteSchedulesListAsync().ConfigureAwait(false);
                    response = result.Item1;
                    error = result.Item2;
                }
                else
                {
                    response = manager.GetRouteSchedulesList(out error);
                }
            }
            else if (useAsync)
            {
                var result = await manager.GetRouteScheduleListWithPaginationAsync(pagination).ConfigureAwait(false);
                response = result.Item1;
                error = result.Item2;
            }
            else
            {
                response = manager.GetRouteScheduleListWithPagination(pagination, out error);
            }
            int exitCode = PrintRoutes(response, error);
            if (exitCode == 0 && response is RouteScheduleListWithPagination paginated && paginated.Meta != null)
                Console.WriteLine($"Page {paginated.Meta.CurrentPage}; total {paginated.Meta.Total}.");
            return exitCode;
        }

        private static int PrintRoutes(RouteScheduleList response, ResultResponse error)
        {
            if (response?.Data == null || error != null) return RequestFailed();
            Console.WriteLine($"Received {response.Data.Length} route schedules.");
            foreach (var route in response.Data)
            {
                if (route != null)
                    Console.WriteLine($"{route.RouteId}: schedule={route.ScheduleUid}, member={route.MemberId}, vehicle={route.VehicleId}");
            }
            return 0;
        }

        private static int RequestFailed()
        {
            Console.Error.WriteLine("The schedule operation did not return a successful result.");
            return 1;
        }

        private static int InvalidPayload()
        {
            Console.Error.WriteLine("Provide a readable, nonempty JSON object whose fields and values the SDK preserves. Omit schedule_uid for update; any route_id must match the command ID.");
            return 2;
        }

        private static int InvalidInput()
        {
            PrintUsage();
            return 2;
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine("Usage: schedules list [<page> <per-page>] [--async]");
            Console.Error.WriteLine("       schedules update <schedule-uid> <payload.json>");
            Console.Error.WriteLine("       schedules update-route <route-id> <payload.json>");
            Console.Error.WriteLine("       schedules delete-items <route-id>");
            Console.Error.WriteLine("Update commands modify existing data; delete-items removes the items of the specified route schedule.");
        }
    }
}