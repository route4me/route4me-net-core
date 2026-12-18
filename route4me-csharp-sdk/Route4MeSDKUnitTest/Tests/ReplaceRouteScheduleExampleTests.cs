using System;
using System.IO;
using System.Linq;
using System.Net;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK.Examples;

namespace Route4MeSDKUnitTest.Tests
{
    public partial class ReplaceRouteScheduleTests
    {
        private string _previousKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;

        [SetUp]
        public void CaptureExampleOutput()
        {
            _previousKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "unused");
            _previousOutput = Console.Out;
            _previousError = Console.Error;
            _output = new StringWriter();
            Console.SetOut(_output);
            Console.SetError(_output);
        }

        [TearDown]
        public void RestoreExampleOutput()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void ReplacementExampleReturnsOnlyCount(int scenario)
        {
            _handler.Kind = scenario % 2;
            var value = scenario < 2 ? "\"{\\\"enabled\\\":true}\"" : "[]";
            _handler.Json = "{\"data\":[{\"route_id\":\"private-returned-id\",\"route_name\":\"private route name\",\"schedule\":{\"name\":\"private schedule name\",\"schedule\":" + value + "}}]}";
            var args = ExampleArguments();
            Assert.That(ReplaceRouteScheduleExample.Run(args), Is.Zero);
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/recurring-routes/route-schedules/replace/" + Uri.EscapeDataString(args[2])));
            Assert.That(_handler.Uri.Query.Trim('?'), Is.Empty);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            var body = JObject.Parse(_handler.Body);
            Assert.That(body.Properties().Select(item => item.Name), Is.EquivalentTo(new[] { "schedule_uid", "member_id", "vehicle_id" }));
            Assert.That(body["schedule_uid"].Value<string>(), Is.EqualTo(args[3]));
            Assert.That(body["member_id"].Value<long>(), Is.EqualTo(9007199254740991));
            Assert.That(body["vehicle_id"].Value<string>(), Is.EqualTo(args[5]));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Route-schedule records returned: 1"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void ReplacementExampleRejectsUnconfirmedResult(int scenario)
        {
            _handler.Kind = scenario % 2;
            _handler.Json = new[] { "{}", "{\"data\":null}", "{\"data\":[]}", "private malformed body", "{\"data\":[{\"route_id\":\"private response\"}]}", "{\"data\":[{\"route_id\":\"private response\"}]}" }[scenario];
            if (scenario >= 4) _handler.Status = HttpStatusCode.BadRequest;
            Assert.That(ReplaceRouteScheduleExample.Run(ExampleArguments()), Is.EqualTo(1));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("No usable replacement result was returned. Check the route schedule before retrying; the request may have taken effect."));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void ReplacementExampleRejectsInvalidInput(int scenario)
        {
            var args = ExampleArguments();
            switch (scenario)
            {
                case 0: args[1] = "--async"; break;
                case 1: args[2] = string.Empty; break;
                case 2: args[2] = ".."; break;
                case 3: args[3] = "--help"; break;
                case 4: args = args.Concat(new[] { "--async" }).ToArray(); break;
                case 5: args[4] = "0"; break;
                case 6: args[4] = "1.5"; break;
                default: args[5] = string.Empty; break;
            }
            Assert.That(ReplaceRouteScheduleExample.Run(args), Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
            Assert.That(_output.ToString(), Does.StartWith("Usage: replace-route-schedule --replace"));
            Assert.That(_output.ToString(), Does.Not.Contain("private"));
        }

        [Test]
        public void ReplacementExampleHelpNeedsNoKey()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(ReplaceRouteScheduleExample.Run(new[] { "replace-route-schedule", "--help" }), Is.Zero);
            Assert.That(_handler.Requests, Is.Zero);
            Assert.That(_output.ToString(), Does.StartWith("Usage: replace-route-schedule --replace"));
        }

        [Test]
        public void ReplacementExampleMissingKeySendsNothing()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(ReplaceRouteScheduleExample.Run(ExampleArguments()), Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Set ROUTE4ME_API_KEY before replacing a route schedule."));
        }

        private static string[] ExampleArguments()
        {
            return new[] { "replace-route-schedule", "--replace", "private-route.v1 /%?#", "private-schedule.v1 /%?#", "9007199254740991", "private-vehicle.v1 /%?#" };
        }
    }
}