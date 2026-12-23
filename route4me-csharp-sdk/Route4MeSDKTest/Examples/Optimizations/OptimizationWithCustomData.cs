using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

namespace Route4MeSDK.Examples;

public sealed partial class Route4MeExamples
{
    /// <summary>
    ///     Creates an optimization with route custom data (parameters.custom_data): every route the
    ///     optimization makes gets the same keys and values as its route custom data. The API stores
    ///     the values as text. The test optimization and its routes are removed at the end, unless it is
    ///     still solving after 2 minutes: then it is kept and its ID printed.
    /// </summary>
    public void OptimizationWithCustomData()
    {
        var route4Me = new Route4MeManager(ActualApiKey);

        var optimizationParameters = new OptimizationParameters
        {
            Parameters = new RouteParameters
            {
                RouteName = "Optimization with route custom data " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                AlgorithmType = AlgorithmType.TSP,
                Optimize = Optimize.Distance.Description(),
                CustomData = new Dictionary<string, string>
                {
                    { "customer_ref", "A-1024" },
                    { "shift", "night" }
                }
            },
            Addresses =
            [
                new Address { AddressString = "Depot", IsDepot = true, Latitude = 38.259326, Longitude = -85.814979 },
                new Address { AddressString = "Stop 1", Latitude = 38.252665, Longitude = -85.757384, Time = 300 },
                new Address { AddressString = "Stop 2", Latitude = 38.235424, Longitude = -85.743244, Time = 300 }
            ]
        };

        var optimization = route4Me.RunOptimization(optimizationParameters, out string errorString);

        if (optimization == null)
        {
            Console.WriteLine("RunOptimization failed: " + errorString);
            return;
        }

        var optimizationId = optimization.OptimizationProblemId;

        Console.WriteLine($"Optimization {optimizationId}, custom data: " +
                          string.Join(", ", (optimization.Parameters?.CustomData ?? [])
                              .Select(pair => pair.Key + "=" + pair.Value)));

        // The optimization may still be solving: the routes exist once it is done.
        var deadline = DateTime.UtcNow.AddMinutes(2);

        while (IsSolving(optimization.State) && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(TimeSpan.FromSeconds(5));

            var latest = route4Me.GetOptimization(
                new OptimizationParameters { OptimizationProblemID = optimizationId },
                out errorString);

            if (latest == null)
            {
                Console.WriteLine("GetOptimization failed: " + errorString);
            }
            else
            {
                optimization = latest;
            }
        }

        if (IsSolving(optimization.State))
        {
            // Removing it now would leave behind the routes it is still making.
            Console.WriteLine($"Optimization {optimizationId} is still solving: remove it and its routes later.");
            return;
        }

        // Only now is it safe to remove: the shared cleanup list must not hold a solving optimization.
        OptimizationsToRemove = [optimizationId];

        RoutesToRemove = optimization.Routes?.Select(route => route.RouteId).ToList() ?? [];

        // Each route gets the map as its route custom data.
        var route4MeV5 = new Route4MeManagerV5(ActualApiKey);

        foreach (var routeId in RoutesToRemove)
        {
            var routeCustomData = route4MeV5.GetRouteCustomDataDedicated(routeId, out var resultResponse);

            if (routeCustomData == null)
            {
                PrintFailResponse(resultResponse, "GetRouteCustomDataDedicated");
                continue;
            }

            Console.WriteLine($"Route {routeId}, route custom data: " +
                              string.Join(", ", routeCustomData
                                  .Select(pair => pair.Key + "=" + pair.Value)));
        }

        // Removing an optimization leaves its routes, so they are removed first.
        RemoveTestRoutes();
        RemoveTestOptimizations();
    }

    /// <summary>
    ///     True while the optimization can still change. State 7 means cancelled in the API,
    ///     so it counts as final.
    /// </summary>
    private static bool IsSolving(OptimizationState state)
    {
        return state == OptimizationState.New || state == OptimizationState.Initial
               || state == OptimizationState.MatrixProcessing || state == OptimizationState.Optimizing
               || state == OptimizationState.ComputingDirections;
    }
}