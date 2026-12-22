using System;
using System.Collections.Generic;

using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

namespace Route4MeSDK.Examples
{
    public sealed partial class Route4MeExamples
    {
        /// <summary>
        /// The example refers to the process of running an optimization with route custom data:
        /// the optimization writes parameters.custom_data onto every route it creates,
        /// and the V5 route custom data API reads it back from each route.
        /// </summary>
        public void OptimizationWithCustomData()
        {
            var route4Me = new Route4MeManager(ActualApiKey);
            var route4MeV5 = new Route4MeManagerV5(ActualApiKey);

            var optimizationParameters = new OptimizationParameters
            {
                Addresses = new[]
                {
                    new Address
                    {
                        AddressString = "3634 W Market St, Fairlawn, OH 44333",
                        IsDepot = true,
                        Latitude = 41.135762259364,
                        Longitude = -81.629313826561
                    },
                    new Address
                    {
                        AddressString = "1218 Ruth Ave, Cuyahoga Falls, OH 44221",
                        Latitude = 41.143505096435,
                        Longitude = -81.46549987793
                    },
                    new Address
                    {
                        AddressString = "512 Florida Pl, Barberton, OH 44203",
                        Latitude = 41.003671512008,
                        Longitude = -81.598461046815
                    }
                },
                Parameters = new RouteParameters
                {
                    RouteName = "Custom data " + DateTime.Now.ToString("yyyyMMddHHmmss"),
                    AlgorithmType = AlgorithmType.TSP,
                    Optimize = Optimize.Distance.Description(),
                    DistanceUnit = DistanceUnit.MI.Description(),
                    // Up to 100 keys; a key holds 1 to 50 characters, a value up to 255.
                    CustomData = new Dictionary<string, string>
                    {
                        { "region", "northeast" },
                        { "contract", "C-1042" }
                    }
                }
            };

            var dataObject = route4Me.RunOptimization(optimizationParameters, out var errorString);

            PrintExampleOptimizationResult(dataObject, errorString);

            foreach (var route in dataObject?.Routes ?? Array.Empty<DataObjectRoute>())
            {
                var customData = route4MeV5.GetRouteCustomDataDedicated(route.RouteId, out var resultResponse);

                if (resultResponse != null)
                {
                    PrintFailResponse(resultResponse, "OptimizationWithCustomData");
                    continue;
                }

                foreach (var pair in customData ?? new Dictionary<string, string>())
                {
                    Console.WriteLine($"Route {route.RouteId}: {pair.Key} = {pair.Value}");
                }
            }

            if (dataObject?.OptimizationProblemId != null)
            {
                route4Me.RemoveOptimization(new[] { dataObject.OptimizationProblemId }, out _);
            }
        }
    }
}
