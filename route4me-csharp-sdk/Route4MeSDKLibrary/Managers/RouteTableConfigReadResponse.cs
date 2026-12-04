using System.IO;
using System.Runtime.Serialization.Json;
using System.Xml;
using System.Xml.Linq;

using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKLibrary.Managers
{
    // The public configuration models use their CLR names with DataContractJsonSerializer.
    // Normalize the documented response names only on the two route table configuration reads.
    internal sealed class RouteTableConfigReadResponse
    {
        internal RouteDataTableConfigResponse Value { get; private set; }

        internal static RouteTableConfigReadResponse Read(Stream stream)
        {
            XElement root;
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(stream, XmlDictionaryReaderQuotas.Max))
                root = ReadSections(reader);

            var capabilities = UseModelName(root, "api_capabilities", nameof(RouteDataTableConfigResponse.ApiCapabilities));
            if (capabilities != null)
            {
                UseModelName(capabilities, "sortable_fields", nameof(ApiCapabilitiesCls.SortableFields));
                UseModelName(capabilities, "sortable_fields_combinations", nameof(ApiCapabilitiesCls.SortableFieldsCombinations));
                UseModelName(capabilities, "multi_sorting_enabled", nameof(ApiCapabilitiesCls.MultiSortingEnabled));
                UseModelName(capabilities, "filterable_fields", nameof(ApiCapabilitiesCls.FilterableFields));
                UseModelName(capabilities, "search", nameof(ApiCapabilitiesCls.Search));
            }

            var preferences = UseModelName(root, "api_preferences", nameof(RouteDataTableConfigResponse.ApiPreferences));
            if (preferences != null)
            {
                UseModelName(preferences, "force_server_side_search", nameof(ApiPreferencesCls.ForceServerSideSearch));
                UseModelName(preferences, "partial_load", nameof(ApiPreferencesCls.PartialLoad));
                UseModelName(preferences, "simple_pagination", nameof(ApiPreferencesCls.SimplePagination));
            }

            var serializer = new DataContractJsonSerializer(typeof(RouteDataTableConfigResponse),
                new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
            using (var reader = root.CreateReader())
            {
                var value = (RouteDataTableConfigResponse)serializer.ReadObject(reader);
                return value == null ? null : new RouteTableConfigReadResponse { Value = value };
            }
        }

        private static XElement ReadSections(XmlDictionaryReader reader)
        {
            reader.MoveToContent();
            if (reader.GetAttribute("type") != "object") return (XElement)XNode.ReadFrom(reader);

            var root = new XElement("root", new XAttribute("type", "object"));
            bool empty = reader.IsEmptyElement;
            reader.ReadStartElement();
            if (empty) return root;

            while (reader.MoveToContent() == XmlNodeType.Element)
            {
                switch (reader.LocalName)
                {
                    case "api_capabilities":
                    case "api_preferences":
                    case nameof(RouteDataTableConfigResponse.ApiCapabilities):
                    case nameof(RouteDataTableConfigResponse.ApiPreferences):
                        root.Add(XNode.ReadFrom(reader));
                        break;
                    default:
                        reader.Skip();
                        break;
                }
            }
            return root;
        }

        private static XElement UseModelName(XElement parent, string wireName, string modelName)
        {
            // Keep the original value, including an explicit null, when both names are supplied.
            var original = parent.Element(modelName);
            if (original != null) return original;

            var field = parent.Element(wireName);
            if (field != null) field.Name = modelName;
            return field;
        }
    }
}