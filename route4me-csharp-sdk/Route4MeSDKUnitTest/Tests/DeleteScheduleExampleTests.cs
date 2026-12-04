using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Web;

using NUnit.Framework;

using Route4MeSDK.Examples;

using Route4MeSDKLibrary.QueryTypes.V5.Schedules;

namespace Route4MeSDKUnitTest.Tests
{
    public partial class DeleteScheduleTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void ExampleCleanupGuardFollowsSerializedKey(bool withRoutes)
        {
            _handler.Json = "{\"data\":[{\"schedule\":\"private text\"}]}";
            var query = HttpUtility.ParseQueryString(new DeleteScheduleParameters { WithRoutes = withRoutes }.Serialize());
            var hasCanonicalKey = query.AllKeys.Contains("with-routes");
            var response = RunExample(Arguments(withRoutes));
            Assert.That(response.Item1, Is.EqualTo(hasCanonicalKey ? 0 : 2));
            Assert.That(_handler.Requests, Is.EqualTo(hasCanonicalKey ? 1 : 0));
            Assert.That(response.Item2, Does.Contain(hasCanonicalKey ? "Schedule response records: 1" : "cannot send the documented cleanup choice"));
            Assert.That(response.Item2, Does.Not.Contain("private text"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        [TestCase(11)]
        public void DeleteExampleRejectsAmbiguousInput(int scenario)
        {
            var arguments = new[]
            {
                null,
                Array.Empty<string>(),
                new[] { "delete-schedule" },
                new[] { "delete-schedule", "id", "--keep-routes" },
                new[] { "delete-schedule", "--delete", "id", "--async" },
                new[] { "delete-schedule", "--delete", "--help", "--keep-routes" },
                new[] { "delete-schedule", "--delete", ".", "--keep-routes" },
                new[] { "delete-schedule", "--delete", "..", "--keep-routes" },
                new[] { "delete-schedule", "--delete", " ", "--keep-routes" },
                new[] { "delete-schedule", "--delete", "id\n", "--keep-routes" },
                new[] { "delete-schedule", "--delete", "https://example.invalid/id", "--keep-routes" },
                new[] { "delete-schedule", "--delete", "id", "--keep-routes", "--delete-associated-routes" }
            }[scenario];
            Assert.That(RunExample(arguments).Item1, Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
        }

        [Test]
        public void DeleteExampleHelpNeedsNoKey()
        {
            var response = RunExample(new[] { "delete-schedule", "--help" }, null);
            Assert.That(response.Item1, Is.Zero);
            Assert.That(response.Item2, Does.Contain("--delete-associated-routes"));
            Assert.That(_handler.Requests, Is.Zero);
        }

        [Category("DeleteScheduleIntegration")]
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        [TestCase(11)]
        public void DeleteExampleReturnsOnlyRecordCounts(int scenario)
        {
            _handler.Kind = scenario % 2;
            var withRoutes = scenario / 2 % 2 != 0;
            var shape = scenario / 4;
            _handler.Json = shape == 0 ? "{\"data\":[{\"name\":\"private name\",\"schedule_uid\":\"private uid\",\"schedule\":\"private text\"}]}"
                : shape == 1 ? "{\"data\":[{\"schedule\":[]},{\"schedule\":[]}]}" : "{\"data\":[]}";
            var arguments = Arguments(withRoutes);
            var response = RunExample(arguments);
            Assert.That(response.Item1, Is.Zero);
            Assert.That(response.Item2.Trim(), Is.EqualTo("Schedule response records: " + (shape == 0 ? 1 : shape == 1 ? 2 : 0)));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method.Method, Is.EqualTo("DELETE"));
            Assert.That(_handler.Uri.AbsolutePath, Does.EndWith("/schedules/" + Uri.EscapeDataString(arguments[2])));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query.AllKeys.Where(key => !string.IsNullOrEmpty(key)), Is.EqualTo(new[] { "with-routes" }));
            Assert.That(query.GetValues("with-routes"), Is.EqualTo(new[] { withRoutes ? "1" : "0" }));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
        }

        [Category("DeleteScheduleIntegration")]
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        [TestCase(11)]
        [TestCase(12)]
        [TestCase(13)]
        [TestCase(14)]
        [TestCase(15)]
        [TestCase(16)]
        [TestCase(17)]
        public void DeleteExampleDoesNotConfirmUnusableResponse(int scenario)
        {
            _handler.Kind = scenario % 2;
            _handler.Json = new[] { "null", "{}", "{\"data\":null}", "{\"data\":[null]}", "{\"data\":[{\"schedule\":{}}]}", "{\"data\":[{\"schedule\":true}]}", "{broken", "", "{\"data\":1}" }[scenario / 2];
            AssertUnconfirmed(RunExample(Arguments(false)));
        }

        [Category("DeleteScheduleIntegration")]
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void DeleteExampleRejectsSuccessShapedHttpErrors(int scenario)
        {
            _handler.Kind = scenario % 2;
            _handler.Status = scenario < 2 ? HttpStatusCode.BadRequest : HttpStatusCode.NotFound;
            _handler.Json = "{\"data\":[{\"name\":\"private name\",\"schedule\":\"private text\"}]}";
            AssertUnconfirmed(RunExample(Arguments(true)));
        }

        [Category("DeleteScheduleIntegration")]
        [Test]
        public void DeleteExampleMissingKeySendsNoRequest()
        {
            var response = RunExample(Arguments(false), null);
            Assert.That(response.Item1, Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
            Assert.That(response.Item2, Does.Contain("Set ROUTE4ME_API_KEY"));
        }

        private void AssertUnconfirmed(Tuple<int, string> response)
        {
            Assert.That(response.Item1, Is.EqualTo(1));
            Assert.That(response.Item2.Trim(), Is.EqualTo("Deletion outcome could not be confirmed. Check the schedule before retrying."));
            Assert.That(_handler.Requests, Is.EqualTo(1));
        }

        private static string[] Arguments(bool withRoutes)
        {
            return new[] { "delete-schedule", "--delete", "private.schedule /%2F?雪", withRoutes ? "--delete-associated-routes" : "--keep-routes" };
        }

        private static Tuple<int, string> RunExample(string[] args, string apiKey = "unused")
        {
            var previousKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            var previousOutput = Console.Out;
            var previousError = Console.Error;
            using (var output = new StringWriter())
            {
                try
                {
                    Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", apiKey);
                    Console.SetOut(output);
                    Console.SetError(output);
                    var exitCode = DeleteScheduleExample.Run(args);
                    return Tuple.Create(exitCode, output.ToString());
                }
                finally
                {
                    Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", previousKey);
                    Console.SetOut(previousOutput);
                    Console.SetError(previousError);
                }
            }
        }
    }
}