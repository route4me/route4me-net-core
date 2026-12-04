using System;
using System.Collections.Generic;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture(false)]
    [TestFixture(true)]
    public class MemberCustomDataSnapshotTests
    {
        private readonly bool _useTeamResponse;
        private Func<Dictionary<string, string>> _read;
        private Action<Dictionary<string, string>> _write;
        private object _member;

        public MemberCustomDataSnapshotTests(bool useTeamResponse)
        {
            _useTeamResponse = useTeamResponse;
        }

        [SetUp]
        public void CreateMember()
        {
            if (_useTeamResponse)
            {
                var team = new TeamResponse();
                _member = team;
                _read = () => team.CustomData;
                _write = values => team.CustomData = values;
            }
            else
            {
                var member = new MemberParametersV4();
                _member = member;
                _read = () => member.custom_data;
                _write = values => member.custom_data = values;
            }
        }

        [Test]
        public void AssigningCopiesAndNormalizesInput()
        {
            var input = new Dictionary<string, string> { { "zone", null } };
            _write(input);
            input["zone"] = "east";
            input.Add("team", "north");

            Assert.That(_read()["zone"], Is.EqualTo(""));
            Assert.That(_read().ContainsKey("team"), Is.False);
            var sent = Serialized()["custom_data"];
            Assert.That(sent["zone"].Value<string>(), Is.EqualTo(""));
            Assert.That(sent["team"], Is.Null);
        }

        [Test]
        public void AssigningAnEditedSnapshotPersistsTheChange()
        {
            _write(new Dictionary<string, string> { { "zone", "east" } });
            var earlier = _read();
            var edited = _read();
            edited["zone"] = "west";
            Assert.That(_read()["zone"], Is.EqualTo("east"));
            Assert.That(Serialized()["custom_data"]["zone"].Value<string>(), Is.EqualTo("east"));

            _write(edited);
            edited.Clear();
            Assert.That(earlier["zone"], Is.EqualTo("east"));
            Assert.That(_read()["zone"], Is.EqualTo("west"));
            Assert.That(Serialized()["custom_data"]["zone"].Value<string>(), Is.EqualTo("west"));
        }

        [Test]
        public void NullAndEmptyStayDistinct()
        {
            Assert.That(_read(), Is.Null);
            _write(new Dictionary<string, string>());
            Assert.That(_read(), Is.Empty);
            Assert.That(Serialized()["custom_data"], Is.TypeOf<JObject>());

            var previous = _read();
            _write(null);
            previous.Add("new", "value");
            Assert.That(_read(), Is.Null);
            Assert.That(Serialized()["custom_data"], Is.Null);
        }

        [Test]
        public void SnapshotRetainsTheStoredKeySpellingAndCaseSensitivity()
        {
            _write(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "Zone", "A" } });
            var snapshot = _read();
            Assert.That(snapshot.ContainsKey("zone"), Is.False);
            snapshot.Add("zone", "B");
            _write(snapshot);
            var sent = Serialized()["custom_data"];
            Assert.That(sent["Zone"].Value<string>(), Is.EqualTo("A"));
            Assert.That(sent["zone"].Value<string>(), Is.EqualTo("B"));
        }

        private JObject Serialized()
        {
            return JObject.Parse(R4MeUtils.SerializeObjectToJson(_member, true));
        }
    }
}