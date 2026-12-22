using System.Collections.Generic;
using System.IO;
using System.Text;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    internal class OptimizationCustomDataTests
    {
        private const string ResponseJson =
            "{\"optimization_problem_id\":\"0E3A2F6C1B5D4E7F8A9B0C1D2E3F4A5B\"," +
            "\"parameters\":{\"route_name\":\"r\",\"custom_data\":{\"12\":\"a\",\"region\":\"north\"}}}";

        private static readonly Dictionary<string, string> CustomData =
            new Dictionary<string, string> { { "region", "north" } };

        [Test]
        public void SerializeOptimizationParameters_SendsCustomDataAsObject_WithBothSerializers()
        {
            var v4 = new OptimizationParameters { Parameters = new RouteParameters { CustomData = CustomData } };
            var v5 = new Route4MeSDK.QueryTypes.V5.OptimizationParameters
            {
                Parameters = new Route4MeSDK.DataTypes.V5.RouteParameters { CustomData = CustomData }
            };

            foreach (object payload in new object[] { v4, v5 })
            {
                Assert.That(R4MeUtils.SerializeObjectToJson(payload),
                    Does.Contain("\"custom_data\":{\"region\":\"north\"}"));
                Assert.That(R4MeUtils.SerializeObjectToJson(payload, true),
                    Does.Contain("\"custom_data\":{\"region\":\"north\"}"));
            }
        }

        [Test]
        public void SerializeRouteParameters_OmitsNullAndSendsEmptyMapToRemoveIt()
        {
            var notSet = R4MeUtils.SerializeObjectToJson(new RouteParameters());
            var clearV4 = R4MeUtils.SerializeObjectToJson(
                new RouteParameters { CustomData = new Dictionary<string, string>() });
            var clearV5 = R4MeUtils.SerializeObjectToJson(
                new Route4MeSDK.DataTypes.V5.RouteParameters { CustomData = new Dictionary<string, string>() });

            Assert.That(notSet, Does.Not.Contain("custom_data"));
            Assert.That(clearV4, Does.Contain("\"custom_data\":{}"));
            Assert.That(clearV5, Does.Contain("\"custom_data\":{}"));
        }

        [Test]
        public void DeserializeOptimizationResponse_ReadsCustomData_WithBothReaders()
        {
            var parsed = new[]
            {
                ReadStream(s => s.ReadObject<DataObject>()),
                ReadStream(s => s.ReadObjectNew<DataObject>())
            };

            foreach (var dataObject in parsed)
            {
                Assert.That(dataObject.Parameters.CustomData["region"], Is.EqualTo("north"));
                Assert.That(dataObject.Parameters.CustomData["12"], Is.EqualTo("a"));
            }

            var v5 = R4MeUtils.ReadObjectNew<Route4MeSDK.DataTypes.V5.DataObject>(ResponseJson);
            Assert.That(v5.Parameters.CustomData["region"], Is.EqualTo("north"));
        }

        private static DataObject ReadStream(System.Func<Stream, DataObject> read)
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(ResponseJson)))
            {
                return read(stream);
            }
        }
    }
}
