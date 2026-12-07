using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;

namespace Route4Me.MemberSnapshotBenchmarks
{
    internal static class Verification
    {
        internal static void Run()
        {
            var operations = 0;
            var controls = 0;
            var serializations = 0;
            var editBatches = 0;
            foreach (var count in new[] { -1, 0, 1, 16, 1024 })
                foreach (var ignoreCase in new[] { false, true })
                {
                    foreach (var v5 in new[] { false, true })
                    {
                        CheckRead(v5, SnapshotInput.Create(count, ignoreCase), ref serializations);
                        CheckWrite(v5, SnapshotInput.Create(count, ignoreCase), ref serializations);
                        CheckEditAssign(v5, SnapshotInput.Create(count, ignoreCase), ref serializations);
                        operations += 3;
                    }
                    CheckControls(SnapshotInput.Create(count, ignoreCase));
                    controls += 4;
                    CheckEditBatches(count, ignoreCase);
                    editBatches += 4;
                }
            Require(operations == 60 && controls == 40 && serializations == 180 && editBatches == 40, "Incomplete verification matrix.");
            Console.WriteLine("Verified 60 public member cases, 40 copy controls, 180 serialized comparisons and 40 reset edit batches.");
        }

        private static void CheckRead(bool v5, Dictionary<string, string> source, ref int serializations)
        {
            var member = new MemberAccess(v5);
            var expected = Expected(source);
            member.Write(source);
            var first = member.Read();
            var second = member.Read();
            AssertValues(expected, first);
            AssertValues(expected, second);
            if (first != null)
            {
                Require(!ReferenceEquals(first, second) && !ReferenceEquals(first, source), "Getter reused an exposed dictionary.");
                first.Clear();
                first.Add("snapshot-only", null);
                AssertValues(expected, second);
                AssertValues(expected, member.Read());
            }
            CheckSerialized(member, expected, ref serializations);
        }

        private static void CheckWrite(bool v5, Dictionary<string, string> source, ref int serializations)
        {
            var member = new MemberAccess(v5);
            member.Write(new Dictionary<string, string> { { "previous", "stored" } });
            var earlier = member.Read();
            var unchangedSource = Clone(source);
            var expected = Expected(source);
            member.Write(source);
            AssertSource(unchangedSource, source);
            if (source != null)
            {
                source.Clear();
                source.Add("caller-only", null);
            }
            AssertValues(expected, member.Read());
            Require(earlier.Count == 1 && earlier["previous"] == "stored", "Assignment changed an older snapshot.");
            CheckSerialized(member, expected, ref serializations);
        }

        private static void CheckEditAssign(bool v5, Dictionary<string, string> source, ref int serializations)
        {
            var member = new MemberAccess(v5);
            var original = Expected(source);
            var unchangedSource = Clone(source);
            member.Write(source);
            var earlier = member.Read();
            member.EditAssign();
            var expected = Expected(source) ?? new Dictionary<string, string>(StringComparer.Ordinal);
            expected[SnapshotInput.FirstKey] = SnapshotInput.EditedValue;
            AssertValues(expected, member.Read());
            AssertValues(original, earlier);

            // A consumer may add case-distinct keys and null values, then keep both snapshots alive.
            var edited = member.Read();
            edited["Case"] = "upper";
            edited["case"] = "lower";
            edited["null-edit"] = null;
            AssertValues(expected, member.Read());
            member.Write(edited);
            expected.Add("Case", "upper");
            expected.Add("case", "lower");
            expected.Add("null-edit", string.Empty);
            edited.Clear();
            AssertValues(expected, member.Read());
            AssertValues(original, earlier);
            AssertSource(unchangedSource, source);
            CheckSerialized(member, expected, ref serializations);
        }

        private static void CheckControls(Dictionary<string, string> source)
        {
            var unchangedSource = Clone(source);
            var expected = Expected(source);
            var normalized = Expected(source);
            var copies = new[]
            {
                SnapshotCopies.Loop(source), SnapshotCopies.Presized(source),
                SnapshotCopies.Loop(normalized), SnapshotCopies.AlreadyNormalized(normalized)
            };
            foreach (var copy in copies)
            {
                AssertValues(expected, copy);
                if (copy == null) continue;
                Require(!ReferenceEquals(copy, source) && !ReferenceEquals(copy, normalized), "A control reused its input.");
                copy.Clear();
                copy.Add("copy-only", "changed");
                AssertSource(unchangedSource, source);
                AssertValues(expected, normalized);
            }
        }

        private static void CheckEditBatches(int count, bool ignoreCase)
        {
            var workload = new MemberSnapshotEdits
            {
                EntryCount = count,
                IgnoreCaseInput = ignoreCase
            };
            var initial = Expected(SnapshotInput.Create(count, ignoreCase));
            var edited = Expected(SnapshotInput.Create(count, ignoreCase)) ?? new Dictionary<string, string>(StringComparer.Ordinal);
            edited[SnapshotInput.FirstKey] = SnapshotInput.EditedValue;
            for (var repeat = 0; repeat < 2; repeat++)
            {
                workload.PrepareV4();
                Require(workload.Members.Length == MemberSnapshotEdits.BatchSize, "Incomplete V4 batch.");
                foreach (var member in workload.Members) AssertValues(initial, member.custom_data);
                workload.EditAssignV4();
                foreach (var member in workload.Members) AssertValues(edited, member.custom_data);

                workload.PrepareV5();
                Require(workload.Teams.Length == MemberSnapshotEdits.BatchSize, "Incomplete V5 batch.");
                foreach (var member in workload.Teams) AssertValues(initial, member.CustomData);
                workload.EditAssignV5();
                foreach (var member in workload.Teams) AssertValues(edited, member.CustomData);
            }
        }

        private static void CheckSerialized(MemberAccess member, Dictionary<string, string> expected, ref int comparisons)
        {
            var reference = new MemberAccess(member.IsV5);
            reference.Write(expected);
            for (var serializer = 0; serializer < 3; serializer++)
            {
                var context = $" (V{(member.IsV5 ? 5 : 4)}, serializer {serializer}).";
                var actual = Serialize(member.Model, serializer);
                Require(actual == Serialize(reference.Model, serializer), "Serialized SDK result differs from the normalized reference" + context);
                var body = ParseObject(actual);
                var property = body.Property("custom_data");
                Require(body.Property("CustomData") == null, "Custom data used the CLR name instead of custom_data" + context);
                if (expected == null)
                {
                    // V4 has no class DataContract: the default serializer infers its public properties.
                    // V5's annotated member and both Newtonsoft routes omit this null value.
                    if (!member.IsV5 && serializer == 0)
                        Require(property != null && property.Value.Type == JTokenType.Null, "V4's inferred null custom_data member changed" + context);
                    else
                        Require(property == null, "Null custom data was not omitted" + context);
                }
                else
                {
                    Require(property?.Value is JObject, "custom_data was not an object" + context);
                    var values = (JObject)property.Value;
                    Require(values.Properties().Select(entry => entry.Name).SequenceEqual(expected.Keys), "Serialized key spelling or order changed" + context);
                    foreach (var pair in expected)
                        Require(values[pair.Key].Type == JTokenType.String && values[pair.Key].Value<string>() == pair.Value,
                            "Serialized value normalization or exact string changed" + context);
                }
                comparisons++;
            }
        }

        private static string Serialize(object member, int serializer)
        {
            if (serializer == 0) return R4MeUtils.SerializeObjectToJson(member);
            return serializer == 1 ? R4MeUtils.SerializeObjectToJson(member, true)
                : R4MeUtils.SerializeObjectToJson(member, Array.Empty<string>());
        }

        private static JObject ParseObject(string json)
        {
            using (var text = new StringReader(json))
            using (var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None })
                return JObject.Load(reader);
        }

        private static Dictionary<string, string> Clone(Dictionary<string, string> source)
        {
            return source == null ? null : new Dictionary<string, string>(source, source.Comparer);
        }

        private static Dictionary<string, string> Expected(Dictionary<string, string> source)
        {
            if (source == null) return null;
            return source.ToDictionary(pair => pair.Key, pair => pair.Value ?? string.Empty, StringComparer.Ordinal);
        }

        private static void AssertSource(Dictionary<string, string> expected, Dictionary<string, string> actual)
        {
            if (expected == null)
            {
                Require(actual == null, "Null input changed.");
                return;
            }
            Require(actual.Count == expected.Count && actual.Comparer.Equals(expected.Comparer), "Input count or comparer changed.");
            foreach (var pair in expected)
                Require(actual.TryGetValue(pair.Key, out var value) && value == pair.Value, "Caller-owned entry changed.");
        }

        private static void AssertValues(Dictionary<string, string> expected, Dictionary<string, string> actual)
        {
            if (expected == null)
            {
                Require(actual == null, "Null and empty snapshots were conflated.");
                return;
            }
            Require(actual != null && actual.Count == expected.Count, "Snapshot count changed.");
            Require(!actual.Comparer.Equals("Case", "case") && !actual.Comparer.Equals("é", "e\u0301"), "Snapshot comparer is not ordinal.");
            Require(actual.Keys.SequenceEqual(expected.Keys), "Snapshot key spelling or order changed.");
            foreach (var pair in expected)
                Require(actual.TryGetValue(pair.Key, out var value) && value == pair.Value, "Snapshot value changed.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private sealed class MemberAccess
        {
            internal bool IsV5 { get; }
            internal object Model { get; }

            internal MemberAccess(bool v5)
            {
                IsV5 = v5;
                Model = v5 ? (object)new TeamResponse() : new MemberParametersV4();
            }

            internal Dictionary<string, string> Read()
            {
                return IsV5 ? MemberOperations.Read((TeamResponse)Model) : MemberOperations.Read((MemberParametersV4)Model);
            }

            internal void Write(Dictionary<string, string> values)
            {
                if (IsV5) MemberOperations.Write((TeamResponse)Model, values);
                else MemberOperations.Write((MemberParametersV4)Model, values);
            }

            internal void EditAssign()
            {
                if (IsV5) MemberOperations.EditAssign((TeamResponse)Model);
                else MemberOperations.EditAssign((MemberParametersV4)Model);
            }
        }
    }
}