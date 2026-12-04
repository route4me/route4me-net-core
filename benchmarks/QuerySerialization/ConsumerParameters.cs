using Route4MeSDK.QueryTypes;

namespace Route4Me.QuerySerializationBenchmarks
{
    // Consumer-defined types deliberately use only the public SDK surface.
    public class ConsumerParameters : GenericParameters
    {
        public ConsumerParameters(bool numericBooleans)
        {
            ConvertBooleansToInteger = numericBooleans;
        }

        [HttpQueryMember(Name = "page")]
        public int Page { get; set; }

        [HttpQueryMember(Name = "enabled")]
        public bool Enabled { get; set; }

        [HttpQueryMember(Name = "optional")]
        public bool? Optional { get; set; }

        [HttpQueryMember(Name = "amount")]
        public decimal Amount { get; set; }

        [HttpQueryMember(Name = "query")]
        public string Query { get; set; }

        [HttpQueryMember(Name = "explicit_default", DefaultValue = 0, EmitDefaultValue = true)]
        public int ExplicitDefault { get; set; }

        [HttpQueryMember(Name = "null_value", EmitDefaultValue = true)]
        public string NullValue { get; set; }

        [HttpQueryMember(Name = "omitted", EmitDefaultValue = false)]
        public string OmittedValue { get; set; }

        [HttpQueryMember(Name = "dupe")]
        public string DuplicateValue { get; set; }
    }

    public sealed class TaggedConsumerParameters : ConsumerParameters
    {
        public TaggedConsumerParameters(bool numericBooleans) : base(numericBooleans)
        {
        }

        [HttpQueryMember(Name = "tag")]
        public string Tag { get; set; }
    }

    public sealed class RegionalConsumerParameters : ConsumerParameters
    {
        public RegionalConsumerParameters(bool numericBooleans) : base(numericBooleans)
        {
        }

        [HttpQueryMember(Name = "region")]
        public string Region { get; set; }
    }
}