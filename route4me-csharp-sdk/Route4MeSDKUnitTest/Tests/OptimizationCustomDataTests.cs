using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;

using V4 = Route4MeSDK.DataTypes;
using V4Query = Route4MeSDK.QueryTypes;
using V5 = Route4MeSDK.DataTypes.V5;
using V5Query = Route4MeSDK.QueryTypes.V5;

namespace Route4MeSDKUnitTest.Tests;

/// <summary>
///     Offline tests (no network) of the optimization parameter <c>custom_data</c>: the map every route
///     of the optimization gets as its route custom data.
/// </summary>
[TestFixture]
internal class OptimizationCustomDataTests
{
    private static readonly JObject ExpectedCustomData =
        JObject.Parse("{\"customer_ref\":\"A-1024\",\"shift\":\"night\"}");

    // The optimization as the API returns it: values are text, and whole-number keys stay keys.
    private const string OptimizationJson =
        "{\"optimization_problem_id\":\"0A1B2C3D4E5F60718293A4B5C6D7E8F9\",\"state\":4," +
        "\"parameters\":{\"route_name\":\"Day 1\",\"algorithm_type\":1," +
        "\"custom_data\":{\"customer_ref\":\"A-1024\",\"priority\":\"2\",\"12\":\"twelve\"}}," +
        "\"addresses\":[],\"routes\":[]}";

    private const string OptimizationWithoutCustomDataJson =
        "{\"optimization_problem_id\":\"0A1B2C3D4E5F60718293A4B5C6D7E8F9\",\"state\":4," +
        "\"parameters\":{\"route_name\":\"Day 1\",\"algorithm_type\":1},\"addresses\":[],\"routes\":[]}";

    private static readonly Dictionary<string, string> ReadCustomData = new()
    {
        { "customer_ref", "A-1024" }, { "priority", "2" }, { "12", "twelve" }
    };

    // The SDK's DataContract writer and reader, without the fallback to Newtonsoft that
    // R4MeUtils.SerializeObjectToJson has, so a DataContract failure can't pass unnoticed.
    private static readonly DataContractJsonSerializerSettings DataContractSettings = new()
    {
        UseSimpleDictionaryFormat = true
    };

    private static Dictionary<string, string> SampleCustomData()
    {
        return new Dictionary<string, string> { { "customer_ref", "A-1024" }, { "shift", "night" } };
    }

    private static JObject WriteWithDataContract<T>(T value)
    {
        using var stream = new MemoryStream();
        new DataContractJsonSerializer(typeof(T), DataContractSettings).WriteObject(stream, value);
        return JObject.Parse(Encoding.UTF8.GetString(stream.ToArray()));
    }

    private static T ReadWithDataContract<T>(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return stream.ReadObject<T>();
    }

    [Test]
    public void V4Request_SendsCustomDataAsAnObject()
    {
        var request = new V4Query.OptimizationParameters
        {
            Parameters = new V4.RouteParameters { RouteName = "Day 1", CustomData = SampleCustomData() }
        };

        var dataContract = WriteWithDataContract(request);
        var newtonsoft = JObject.Parse(R4MeUtils.SerializeObjectToJson(request, true));

        Assert.That(JToken.DeepEquals(dataContract["parameters"]["custom_data"], ExpectedCustomData), Is.True,
            dataContract.ToString());
        Assert.That(JToken.DeepEquals(newtonsoft["parameters"]["custom_data"], ExpectedCustomData), Is.True,
            newtonsoft.ToString());
    }

    [Test]
    public void V5Request_SendsCustomDataAsAnObject()
    {
        var request = new V5Query.OptimizationParameters
        {
            Parameters = new V5.RouteParameters { RouteName = "Day 1", CustomData = SampleCustomData() }
        };

        var dataContract = WriteWithDataContract(request);
        var newtonsoft = JObject.Parse(R4MeUtils.SerializeObjectToJson(request, true));

        Assert.That(JToken.DeepEquals(dataContract["parameters"]["custom_data"], ExpectedCustomData), Is.True,
            dataContract.ToString());
        Assert.That(JToken.DeepEquals(newtonsoft["parameters"]["custom_data"], ExpectedCustomData), Is.True,
            newtonsoft.ToString());
    }

    [Test]
    public void Requests_EmptyCustomData_SendsAnEmptyObject()
    {
        // On an optimization update, an empty map removes the optimization's map.
        var request = new V4Query.OptimizationParameters
        {
            Parameters = new V4.RouteParameters { CustomData = [] }
        };

        var dataContract = WriteWithDataContract(request)["parameters"]["custom_data"];
        var newtonsoft = JObject.Parse(R4MeUtils.SerializeObjectToJson(request, true))["parameters"]["custom_data"];

        // DeepEquals, not Is.EqualTo: NUnit would also count [] or null as equal to an empty JObject.
        Assert.That(JToken.DeepEquals(dataContract, new JObject()), Is.True, dataContract?.ToString());
        Assert.That(JToken.DeepEquals(newtonsoft, new JObject()), Is.True, newtonsoft?.ToString());
    }

    [Test]
    public void Requests_WithoutCustomData_DoNotSendIt()
    {
        var v4 = new V4Query.OptimizationParameters { Parameters = new V4.RouteParameters { RouteName = "Day 1" } };
        var v5 = new V5Query.OptimizationParameters { Parameters = new V5.RouteParameters { RouteName = "Day 1" } };

        foreach (var json in new[]
                 {
                     WriteWithDataContract(v4), JObject.Parse(R4MeUtils.SerializeObjectToJson(v4, true)),
                     WriteWithDataContract(v5), JObject.Parse(R4MeUtils.SerializeObjectToJson(v5, true))
                 })
        {
            Assert.That(json["parameters"]["custom_data"], Is.Null, json.ToString());
        }
    }

    [Test]
    public void V4Optimization_ReadsCustomData()
    {
        var withDataContract = ReadWithDataContract<V4.DataObject>(OptimizationJson);
        var withNewtonsoft = R4MeUtils.ReadObjectNew<V4.DataObject>(OptimizationJson);

        Assert.That(withDataContract.Parameters.CustomData, Is.EqualTo(ReadCustomData));
        Assert.That(withNewtonsoft.Parameters.CustomData, Is.EqualTo(ReadCustomData));
        Assert.That(withNewtonsoft.Parameters.RouteName, Is.EqualTo("Day 1"));
    }

    [Test]
    public void V5Optimization_ReadsCustomData()
    {
        var withDataContract = ReadWithDataContract<V5.DataObject>(OptimizationJson);
        var withNewtonsoft = R4MeUtils.ReadObjectNew<V5.DataObject>(OptimizationJson);

        Assert.That(withDataContract.Parameters.CustomData, Is.EqualTo(ReadCustomData));
        Assert.That(withNewtonsoft.Parameters.CustomData, Is.EqualTo(ReadCustomData));
    }

    [Test]
    public void Optimizations_WithoutCustomData_ReadAsBefore()
    {
        var v4 = ReadWithDataContract<V4.DataObject>(OptimizationWithoutCustomDataJson);
        var v4New = R4MeUtils.ReadObjectNew<V4.DataObject>(OptimizationWithoutCustomDataJson);
        var v5 = ReadWithDataContract<V5.DataObject>(OptimizationWithoutCustomDataJson);
        var v5New = R4MeUtils.ReadObjectNew<V5.DataObject>(OptimizationWithoutCustomDataJson);

        Assert.That(v4.Parameters.CustomData, Is.Null);
        Assert.That(v4New.Parameters.CustomData, Is.Null);
        Assert.That(v5.Parameters.CustomData, Is.Null);
        Assert.That(v5New.Parameters.CustomData, Is.Null);
        Assert.That(v4New.Parameters.RouteName, Is.EqualTo("Day 1"));
    }
}