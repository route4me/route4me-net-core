using System;
using System.Net.Http;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class AssessmentAlgorithmTests
    {
        private Func<HttpMessageHandler> previousFactory;
        private AssessmentRecordingHandler handler;

        [SetUp]
        public void SetUp()
        {
            handler = new AssessmentRecordingHandler();
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReadsAlgorithmsWithHeaderAuthentication(bool asyncCall)
        {
            handler.Body = "{\"data\":[{\"algo_id\":\"abc\",\"algo_name\":\"detector\",\"algo_params\":{\"precision\":0.1},"
                + "\"created_at\":3000000000,\"detection_type\":0}]}";
            using (var manager = new AssessmentAlgorithmManager("synthetic-key"))
            {
                var algorithms = asyncCall ? await manager.GetSystemAlgorithmsAsync() : manager.GetSystemAlgorithms();
                Assert.That(algorithms.Length, Is.EqualTo(1));
                Assert.That(algorithms[0].AlgorithmId, Is.EqualTo("abc"));
                Assert.That(algorithms[0].AlgorithmName, Is.EqualTo("detector"));
                Assert.That((double)algorithms[0].Parameters["precision"], Is.EqualTo(0.1));
                Assert.That(algorithms[0].CreatedAt, Is.EqualTo(3000000000L));
                Assert.That(algorithms[0].DetectionType, Is.Zero);
            }
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo("https://oa.route4me.com/api/v1/algos/"));
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(handler.ApiKey, Is.EqualTo("synthetic-key"));
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [Test]
        public void EmptyListIsPreserved()
        {
            handler.Body = "{\"data\":[]}";
            using (var manager = new AssessmentAlgorithmManager("synthetic-key"))
            {
                Assert.That(manager.GetSystemAlgorithms(), Is.Empty);
            }
        }
    }
}
