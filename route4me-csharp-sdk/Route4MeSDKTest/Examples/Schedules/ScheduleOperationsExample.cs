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
        /// <param name="args">Command, operation, its inputs, and optional trailing --async.</param>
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
                return await DeleteItems(manager, id, useAsync).ConfigureAwait(false);

            try
            {
                var settings = new JsonSerializerSettings
                {
                    DateParseHandling = DateParseHandling.None,
                    MissingMemberHandling = MissingMemberHandling.Error
                };
                var payload = JsonConvert.DeserializeObject<JObject>(File.ReadAllText(args[3]), settings);
                if (payload == null || !payload.HasValues) return InvalidPayload();
                var serializer = JsonSerializer.Create(settings);
                if (operation == "update")
                {
                    var schedule = payload.ToObject<Schedule>(serializer);
                    // The ID belongs in the path. A fresh body also avoids consuming a fetched object.
                    if (schedule.ScheduleUid != null || payload.Property("schedule_uid") != null) return InvalidPayload();
                    return await UpdateSchedule(manager, id, schedule, useAsync).ConfigureAwait(false);
                }

                var routeSchedule = payload.ToObject<RouteSchedule>(serializer);
                if (routeSchedule.RouteId != null && routeSchedule.RouteId != args[2]) return InvalidPayload();
                return await UpdateRoute(manager, id, routeSchedule, useAsync).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                return InvalidPayload();
            }
            catch (IOException)
            {
                return InvalidPayload();
            }
            catch (UnauthorizedAccessException)
            {
                return InvalidPayload();
            }
        }

        private static async Task<int> UpdateSchedule(SchedulesManagerV5 manager, string id, Schedule payload, bool useAsync)
        {
            ScheduleList response;
            ResultResponse error;
            if (useAsync)
            {
                var result = await manager.UpdateScheduleAsync(id, payload).ConfigureAwait(false);
                response = result.Item1;
                error = result.Item2;
            }
            else
            {
                response = manager.UpdateSchedule(id, payload, out error);
            }
            if (response?.Data == null || error?.Status == false) return RequestFailed();
            Console.WriteLine($"Received {response.Data.Length} schedules.");
            foreach (var schedule in response.Data)
            {
                if (schedule != null) Console.WriteLine($"{schedule.ScheduleUid}: {schedule.Name}");
            }
            return 0;
        }

        private static async Task<int> UpdateRoute(SchedulesManagerV5 manager, string id, RouteSchedule payload, bool useAsync)
        {
            RouteScheduleList response;
            ResultResponse error;
            if (useAsync)
            {
                var result = await manager.UpdateRouteScheduleAsync(id, payload).ConfigureAwait(false);
                response = result.Item1;
                error = result.Item2;
            }
            else
            {
                response = manager.UpdateRouteSchedule(id, payload, out error);
            }
            return PrintRoutes(response, error);
        }

        private static async Task<int> DeleteItems(SchedulesManagerV5 manager, string id, bool useAsync)
        {
            StatusResponse response;
            ResultResponse error;
            if (useAsync)
            {
                var result = await manager.DeleteRouteScheduleItemsAsync(id).ConfigureAwait(false);
                response = result.Item1;
                error = result.Item2;
            }
            else
            {
                response = manager.DeleteRouteScheduleItems(id, out error);
            }
            if (response?.Status != true || error?.Status == false) return RequestFailed();
            Console.WriteLine("Route schedule items deleted.");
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
            if (response?.Data == null || error?.Status == false) return RequestFailed();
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
            Console.Error.WriteLine("Provide a readable, nonempty JSON object using the SDK request fields. Omit schedule_uid for update; any route_id must match the command ID.");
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
            Console.Error.WriteLine("       schedules update <schedule-uid> <payload.json> [--async]");
            Console.Error.WriteLine("       schedules update-route <route-id> <payload.json> [--async]");
            Console.Error.WriteLine("       schedules delete-items <route-id> [--async]");
            Console.Error.WriteLine("Update commands modify existing data; delete-items removes the items of the specified route schedule.");
        }
    }
}