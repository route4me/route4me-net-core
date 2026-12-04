using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Route4Me.QuerySerializationBenchmarks
{
    internal static class WorkloadVerification
    {
        // This mode performs assertions only: no BenchmarkDotNet runner, clocks, GC counters or profiling.
        internal static int Run()
        {
            var previousCulture = CultureInfo.CurrentCulture;
            var checkedOutputs = 0;
            var checkedBatches = 0;
            bool? legacyPrefix = null;
            try
            {
                foreach (var cultureName in new[] { "en-US", "fr-FR" })
                {
                    var culture = CultureInfo.GetCultureInfo(cultureName);
                    CultureInfo.CurrentCulture = culture;
                    foreach (var numericBooleans in new[] { true, false })
                    {
                        foreach (InputSize size in Enum.GetValues(typeof(InputSize)))
                        {
                            foreach (TypePattern pattern in Enum.GetValues(typeof(TypePattern)))
                            {
                                var inputs = QueryWorkloads.CreateBatch(size, pattern, numericBooleans);
                                Require(inputs.Length == 32, "A warm invocation must contain exactly 32 serializations.");
                                var expectedCharacters = 0;
                                for (var index = 0; index < inputs.Length; index++)
                                {
                                    var kind = pattern == TypePattern.Repeated ? ConsumerKind.Basic : (ConsumerKind)(index % 3);
                                    Require(inputs[index].GetType() == TypeFor(kind), "The repeated/mixed runtime type pattern changed.");
                                    var expected = Expected(size, kind, numericBooleans, index, culture);
                                    expectedCharacters += VerifyOutput(inputs[index].Serialize(), expected, ref legacyPrefix,
                                        $"{size}/{pattern}/{kind}/{numericBooleans}/{cultureName}/{index}");
                                    checkedOutputs++;
                                }
                                Require(QueryWorkloads.SerializeBatch(inputs) == expectedCharacters, "The batch must consume every serialized string.");
                                checkedBatches++;
                            }

                            foreach (ConsumerKind kind in Enum.GetValues(typeof(ConsumerKind)))
                            {
                                var input = QueryWorkloads.Create(size, kind, numericBooleans);
                                VerifyOutput(input.Serialize(), Expected(size, kind, numericBooleans, 0, culture), ref legacyPrefix,
                                    $"single/{size}/{kind}/{numericBooleans}/{cultureName}");
                                checkedOutputs++;
                            }
                        }
                    }
                }

                const string golden = "?dupe=first&dupe=second&dupe=property&plain=A+B&page=1&enabled=0&optional=null&amount=12.5&query=synthetic+%26+caf%c3%a9+%2b%3f%23%2f&explicit_default=0&null_value=null";
                Require(Expected(InputSize.Small, ConsumerKind.Basic, true, 0, CultureInfo.GetCultureInfo("en-US")) == golden,
                    "The independent expected-output builder no longer matches its literal golden query.");
                Require(checkedOutputs == 804 && checkedBatches == 24, "The functional workload matrix changed unexpectedly.");
                Console.WriteLine("Verified 804 serialization outputs and 24 batch checks. No performance measurements were run.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }

        private static Type TypeFor(ConsumerKind kind)
        {
            switch (kind)
            {
                case ConsumerKind.Basic: return typeof(ConsumerParameters);
                case ConsumerKind.Tagged: return typeof(TaggedConsumerParameters);
                case ConsumerKind.Regional: return typeof(RegionalConsumerParameters);
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        private static string Expected(InputSize size, ConsumerKind kind, bool numericBooleans, int sequence, CultureInfo culture)
        {
            // Explicit field order and values: no SDK serializer, reflection or NameValueCollection here.
            var pairs = new List<string>
            {
                "dupe=first",
                "dupe=second",
                "dupe=property",
                "plain=A+B"
            };
            var extraPairs = size == InputSize.Small ? 0 : size == InputSize.Typical ? 8 : 64;
            var textCopies = size == InputSize.Small ? 1 : size == InputSize.Typical ? 8 : 64;
            for (var index = 0; index < extraPairs; index++)
            {
                var suffix = index.ToString("D2", CultureInfo.InvariantCulture);
                pairs.Add("extra_" + suffix + "=value_" + suffix);
            }
            // Derived properties precede inherited properties on the selected .NET 10 consumer runtime.
            if (kind == ConsumerKind.Tagged) pairs.Add("tag=tag" + sequence.ToString(CultureInfo.InvariantCulture));
            if (kind == ConsumerKind.Regional) pairs.Add("region=west%2beast");
            pairs.Add("page=" + (sequence + 1).ToString(culture));
            pairs.Add("enabled=" + BooleanText(sequence % 2 != 0, numericBooleans));
            pairs.Add("optional=" + (sequence % 3 == 0 ? "null" : BooleanText(sequence % 3 == 1, numericBooleans)));
            pairs.Add("amount=" + Encode((12.5m + sequence).ToString(culture)));
            var text = string.Empty;
            for (var index = 0; index < textCopies; index++) text += "synthetic & café +?#/";
            pairs.Add("query=" + Encode(text));
            pairs.Add("explicit_default=0");
            pairs.Add("null_value=null");
            return "?" + string.Join("&", pairs);
        }

        private static int VerifyOutput(string actual, string expected, ref bool? legacyPrefix, string caseName)
        {
            // PR #277 corrects only the null-key prefix. All payload bytes must still match exactly.
            var usesLegacyPrefix = actual == "?&" + expected.Substring(1);
            Require(actual == expected || usesLegacyPrefix, "Unexpected output for " + caseName + ".");
            Require(legacyPrefix == null || legacyPrefix.Value == usesLegacyPrefix,
                "The serializer must use one consistent prefix throughout the workload matrix.");
            legacyPrefix = usesLegacyPrefix;
            return actual.Length;
        }

        private static string BooleanText(bool value, bool numericBooleans)
        {
            return numericBooleans ? (value ? "1" : "0") : (value ? "True" : "False");
        }

        private static string Encode(string value)
        {
            // Independent form encoding for this fixture's alphabet, checked against the literal golden query.
            return Regex.Replace(Uri.EscapeDataString(value).Replace("%20", "+"), "%[0-9A-F]{2}", match => match.Value.ToLowerInvariant());
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}