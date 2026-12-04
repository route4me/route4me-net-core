using System;
using System.Globalization;
using System.Text;

namespace Route4Me.QuerySerializationBenchmarks
{
    public enum InputSize { Small, Typical, Large }
    public enum TypePattern { Repeated, Mixed }
    public enum ConsumerKind { Basic, Tagged, Regional }

    public static class QueryWorkloads
    {
        public const int OperationsPerBatch = 32;
        public const string TextUnit = "synthetic & café +?#/";

        public static ConsumerParameters[] CreateBatch(InputSize size, TypePattern pattern, bool numericBooleans)
        {
            var inputs = new ConsumerParameters[OperationsPerBatch];
            for (var index = 0; index < inputs.Length; index++)
                inputs[index] = Create(size, pattern == TypePattern.Repeated ? ConsumerKind.Basic : (ConsumerKind)(index % 3), numericBooleans, index);
            return inputs;
        }

        public static ConsumerParameters Create(InputSize size, ConsumerKind kind, bool numericBooleans, int sequence = 0)
        {
            ConsumerParameters input;
            switch (kind)
            {
                case ConsumerKind.Basic:
                    input = new ConsumerParameters(numericBooleans);
                    break;
                case ConsumerKind.Tagged:
                    input = new TaggedConsumerParameters(numericBooleans) { Tag = "tag" + sequence.ToString(CultureInfo.InvariantCulture) };
                    break;
                case ConsumerKind.Regional:
                    input = new RegionalConsumerParameters(numericBooleans) { Region = "west+east" };
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }

            var extraPairs = size == InputSize.Small ? 0 : size == InputSize.Typical ? 8 : 64;
            var textCopies = size == InputSize.Small ? 1 : size == InputSize.Typical ? 8 : 64;
            var text = new StringBuilder();
            for (var index = 0; index < textCopies; index++) text.Append(TextUnit);

            input.ParametersCollection.Add("dupe", "first");
            input.ParametersCollection.Add("dupe", "second");
            input.ParametersCollection.Add("plain", "A B");
            for (var index = 0; index < extraPairs; index++)
            {
                var suffix = index.ToString("D2", CultureInfo.InvariantCulture);
                input.ParametersCollection.Add("extra_" + suffix, "value_" + suffix);
            }
            input.Page = sequence + 1;
            input.Enabled = sequence % 2 != 0;
            input.Optional = sequence % 3 == 0 ? (bool?)null : sequence % 3 == 1;
            input.Amount = 12.5m + sequence;
            input.Query = text.ToString();
            input.DuplicateValue = "property";
            return input;
        }

        public static int SerializeBatch(ConsumerParameters[] inputs)
        {
            var characterCount = 0;
            for (var index = 0; index < inputs.Length; index++)
                characterCount += inputs[index].Serialize().Length;
            return characterCount;
        }
    }
}