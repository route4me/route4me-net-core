# Route4Me Route Optimization SaaS C# SDK (.net core framework)

### Operational Assessment report settings

Use `OperationalAssessmentReportSettingsManager` to read settings, create or update the supplied settings object, or reset custom settings to defaults. Sync and async methods use an Operational Assessment API key in a header. See the [callable examples and request/response guide](Route4MeSDKTest/Examples/OperationalAssessment/REPORT_SETTINGS.md); the write examples run only when explicitly invoked.

### Detect stops from a vehicle trace

`StopDetectionManager.DetectStops` and `DetectStopsAsync` post the supplied JSON object to Operational Assessment using its API key in the `x-api-key` header. The body contains `vehicle_median_int`, `trace` and `max_distance`. Each trace row contains two coordinate numbers followed by two integers, in that order. Construct those integers as integer tokens to retain wide values. [Detect Stops API](https://route4me.github.io/route4me-api-docs/#detect-stops) · [Published request](https://github.com/route4me/route4me-curl/blob/c96af7da7f3fbd11b71b84e172c10e32401d619c/Linux/Route4Me%20OA/Stops/Stops_detect_stops_data.json) · [Trace schema](https://github.com/route4me/route4me-json-schemas/blob/3dedcaedcd8b23dd13637b8203d91e88a10e496d/oa/Vehicle_trace.json)

```csharp
using Newtonsoft.Json.Linq;
using Route4MeSDKLibrary.Managers;

var request = new JObject
{
    ["vehicle_median_int"] = 8,
    ["trace"] = new JArray { new JArray(0.125m, -0.25m, 1000L, 2L) },
    ["max_distance"] = 20
};
using (var manager = new StopDetectionManager(operationalAssessmentApiKey))
{
    var response = await manager.DetectStopsAsync(request, cancellationToken);
    var stops = (JArray)response["stops"];
}
```

The response object preserves the stop order and additional fields. Each stop can carry `index`, `stop_duration`, `timestamp`, `timestamp_next` and `point`. The SDK reads fractional response values as .NET decimals and integer values as JSON integer tokens. [Response schema](https://github.com/route4me/route4me-json-schemas/blob/3dedcaedcd8b23dd13637b8203d91e88a10e496d/oa/Stops_detect_stops_response.json) · [Callable C# example](Route4MeSDKTest/Examples/OperationalAssessment/StopDetectionExample.cs)

### What does Route4Me do?
In layman's terms Route4Me solves complex variations of the [traveling salesman problem](https://blog.route4me.com/traveling-salesman-problem/) and the [vehicle routing problem](https://blog.route4me.com/vehicle-routing-problems-real-life-solutions/). In more technical terms, Route4Me solves HP-hard logistics problems that span several mathematical and scientific disciplines such as industrial engineering, operations research, algorithmic graph theory, computational geometry, combinatorial optimization, fleet management, field service management, [telematics](https://telematics.route4me.com/).

### What does the Route4Me SDK permit me to do?
This SDK makes it easier for you use the Route4Me API. The API has many features, including [route optimization](https://route4me.io/),  and the primary features are related to creating orders and then [creating optimally sequenced driving routes](https://route4me.com) for many drivers.

### Who can use the Route4Me SDK (and API)?
The service is typically used by organizations who must route many drivers to many destinations. In addition to route optimization for new (future) routes, the API can also be used to analyze historical routes, and to distribute routes to field personnel.

### Who is prohibited from using the Route4Me SDK (and API)?
The Route4Me SDK and API cannot be resold or used in a product or system that competes directly with Route4Me. This means that developers cannot resell route optimization services to other businesses or developers. However, developers can integrate our route optimization SDK/API into their software applications. Developers and startups are also permitted to use our software for internal purposes (i.e. a same day delivery startup).


### How does the API/SDK Integration Work?
A Route4Me customer, integrator, or partner incorporates the Route4Me SDK or API into their code base.
Route4Me permits any paying subscriber to interact with every part of its system using it’s API.
The API is RESTful, which means that it’s web based and can be accessed by other programs and machines
The API/SDK should be used to automate the route planning process, or to generate many routes with minimal manual intervention

### Do optimized routes automatically appear inside my Route4Me account?
Every Route4Me SDK instance needs a unique API key. The API key can be retrieved inside your Route4Me.com account, inside the Settings tab called API. When a route is planned, it appears inside the corresponding Route4Me account. Because Route4Me web and mobile accounts are synchronized, the routes will appear in both environments at the same time.

### Can I test the SDK with other addresses without a valid API Key?
No. The sample API key only permits you to optimize routes with the sample address coordinates that are part of this SDK.

### Does the SDK have rate limits?
The number of requests you can make per second is limited by your current subscription plan. Typically, there are different rate limits for these core features:
Address Geocoding & Address Reverse Geocoding
Route Optimization & Management
Viewing a Route

### What is the recommended integration architecture for the Route4Me SDK?
There are two typical integration strategies that we recommend.  Using this SDK, you can make optimization requests and then the SDK polls the Route4Me API to detect state changes as the optimization progresses. Alternatively, you can provide a webhook/callback url, and the API will notify that callback URL every time there is a state change.

### I don't need route management or mobile capabilities. Can I just use the route planning and route optimization API?
There are no additional costs to use the web interface or the mobile application to view your [optimized routes](https://support.route4me.com/route-planner-routes-list/), which mean that you can use only the API without paying extra
for our web app or mobile app.

### How fast is the route Route4Me Optimization Web Service?
Most routes having less than 200 destinations are optimized in 1 second or less. Larger routes having thousands of stops are split into their 
most reasonably optimal geographical regions, and then each of those regions is independently optimized in parallel. Whether you use polling or push,
you will be able to retrieve all the routes optimized that were created from a large optimization problem set.

### Can I disable optimization when planning routes?
Yes. You can send routes with optimization disabled if you want to conveniently see them on a map, or distribute them to your drivers in the order you prefer.

### Can the API be used for aerial vehicles such as drones or self-driving cars?
Yes. The API can accept lat/lng and an unlimited amount metadata per destination (e.g. altitude, weight, pieces, cubic dimension). The metadata will be preserved as passthrough data by our API, so that the receiving service or device will have access to critical data when our API invokes a webhook callback to the device.

### Are all my optimized routes stored permanently stored in the Route4Me database?
Yes. Unless your contract specificies otherwise, all routes are permanently stored in the database and are no longer accessible to you after your subscription is terminated. Route4Me auto-prunes route data
based on your subscription plan, with more expensive plans typically permitting a longer archival period.


### Can I incorporate your API into my mobile application that requires routing, navigation, or route planning?
Route4Me's route planning and optimization technology can only be added into applications that do not directly compete with Route4Me. 
This means the application’s primary capabilities must be unrelated to route optimization, route planning, or navigation.

### Can I pay you to develop a custom algorithm?
Yes

### Can I use your API and resell it to my customers?
White-labeling and private-labeling Route4Me is possible but the deal's licensing terms vary considerably based on customer count, route count, and the level of support that Route4Me should provide to your customers.

### Does the API/SDK have TMS or EDI, or EDI translator capabilities?
Yes

### Can the API/SDK send notifications back to our system using callbacks, notifications, pushes, or webhooks?

Because Route4Me processes all routes asynchronously, Route4Me will immediately notify the endpoint you specify as a route optimization job progresses through each state of the optimization. Every stage of the route optimization process has a unique stage id.

### Does the Route4Me API and SDK work in my country?
Route4Me.com, as well as all of Route4Me’s mobile applications use the Route4Me SDK’s and API.
Since Route4Me works globally, this means that all of Route4Me’s capabilities are available using the SDK’s in almost every country that has well digitized maps.


### Will the Route4Me API/SDK work in my program on Linux/*Nix/Kubernetes/Docker, Windows, Mac?
Customers are encouraged to select their preferred operating system environment. The Route4Me API/SDK will function on any operating system that supports the preferred programming language of the customer. At this point in time, almost every supported SDK can run on any operating system.


### Does the Route4Me API/SDK require me to buy my own servers?
Route4Me has its own computing infrastructure that you can access using the API and SDKs. Customers typically have to run the SDK code on their own computers and/or servers to access this infrastructure.

### Does Route4Me have an on-premise solution?
Route4Me does not currently lease or sell servers, and does not have on-premise appliance solution. This would only be possible in exceptionally unique scenarios.


### Does the Route4Me API/SDK require me to have my own programmers?
The time required to integrate the SDK can be as little as 1 hour or may take several weeks, depending on the number of features being incorporated into the customer’s application and how much integration testing will be done by the client. A programmer’s involvement is almost always required to use Route4Me’s technology when accessing it through the API.

## 🚀 What's New in Version 7.13.0.0

The SDK now supports **Customer Management API (V5)** — a complete implementation for managing customers in Route4Me.

### Implemented Endpoints
- `GET /api/v5.0/customers/{customer_id}` – Get customer by ID  
- `POST /api/v5.0/customers` – Create new customer  
- `PUT /api/v5.0/customers/{customer_id}` – Update existing customer  
- `DELETE /api/v5.0/customers/{customer_id}` – Delete customer  
- `POST /api/v5.0/customers/list` – Get paginated list of customers  

### Added Files
**Under `Route4MeSDKLibrary`:**
- `Managers/CustomerManagerV5.cs`  
- `DataTypes/V5/Customers/CustomerResource.cs`  
- `DataTypes/V5/Customers/CustomerShowResource.cs`  
- `DataTypes/V5/Customers/CustomerListResource.cs`  
- `DataTypes/V5/Customers/FacilityResource.cs`  
- `DataTypes/V5/Customers/StoreRequest.cs`  
- `DataTypes/V5/Customers/UpdateRequest.cs`  
- `DataTypes/V5/Customers/CustomerListParameters.cs`  
- `DataTypes/V5/Customers/CustomerListFilters.cs`

All endpoints have synchronous and asynchronous variants  
(e.g., `CreateCustomerV5Async`, `GetCustomerByIdV5Async`, etc.).

### Installation and Usage

1. Add reference to Route4MeSDKLibrary.dll
2. Use the class Route4MeSDK.Route4MeManager for accessing the Route4ME API
3. Use methods Route4MeManager.GetRoute(), Route4MeManager.UpdateOptimization() etc. to access the main functionality of Route4Me API.
4. Use generic methods Route4MeManager.GetStringResponseFromAPI() and Route4MeManager.GetJsonObjectFromAPI<T>() for accessing any Route4Me API functionally via custom defined classes (see example in Route4MeSDKTest.SingleDriverRoundTripGeneric.cs)

### Examples and Tests

1. See project Route4MeSDKTest (class Route4MeSDKTest.Examples) for some examples of using Route4MeSDKLibrary
