using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace Hackathon26Win07.Infrastructure.Content
{
    // ファイルの形は読み込みと同じ DTO から作る。項目間の整合性は ContentValidator で検査する。
    internal sealed class ContentSchema
    {
        internal const string DirectoryName = "Assets/Content/Schema";
        readonly DefaultContractResolver resolver = new DefaultContractResolver
        {
            NamingStrategy = new CamelCaseNamingStrategy()
        };
        readonly JObject definitions = new JObject();

        internal static string FileName(string file) => Path.ChangeExtension(file, ".schema.json");

        internal static string Generate(string file)
        {
            var type = file switch
            {
                ContentFiles.Balance => typeof(BalanceData),
                ContentFiles.Visuals => typeof(VisualsData),
                ContentFiles.Text => typeof(TextData),
                _ => throw new ArgumentOutOfRangeException(nameof(file))
            };
            var generator = new ContentSchema();
            var root = new JObject
            {
                ["$schema"] = "http://json-schema.org/draft-07/schema#",
                ["title"] = file
            };
            root.Merge(generator.ObjectShape((JsonObjectContract)generator.resolver.ResolveContract(type)));
            root["properties"]["$schema"]["const"] = "../Schema/" + FileName(file);
            root["definitions"] = generator.definitions;
            return ContentJson.Format(root);
        }

        JObject ObjectShape(JsonObjectContract contract)
        {
            var properties = new JObject();
            var required = new JArray();
            foreach (var property in contract.Properties.Where(p => !p.Ignored).OrderBy(p => p.PropertyName, StringComparer.Ordinal))
            {
                var rule = property.IsRequiredSpecified ? property.Required : contract.ItemRequired ?? Required.Default;
                if (rule == Required.Always || rule == Required.AllowNull) required.Add(property.PropertyName);
                var shape = Shape(property.PropertyType);
                if (rule == Required.AllowNull || rule == Required.Default)
                    shape = new JObject { ["anyOf"] = new JArray(shape, new JObject { ["type"] = "null" }) };
                var description = property.AttributeProvider.GetAttributes(typeof(DescriptionAttribute), true)
                    .OfType<DescriptionAttribute>().FirstOrDefault();
                if (description != null)
                {
                    if (shape["$ref"] != null) shape = new JObject { ["allOf"] = new JArray(shape) };
                    shape["description"] = description.Description;
                }
                properties.Add(property.PropertyName, shape);
            }
            return new JObject
            {
                ["type"] = "object", ["properties"] = properties,
                ["required"] = required, ["additionalProperties"] = false
            };
        }

        JObject Shape(Type type)
        {
            if (type == typeof(string)) return new JObject { ["type"] = "string" };
            if (type == typeof(bool)) return new JObject { ["type"] = "boolean" };
            if (type == typeof(int)) return new JObject
            {
                ["type"] = "integer", ["minimum"] = int.MinValue, ["maximum"] = int.MaxValue
            };
            if (type == typeof(float)) return new JObject
            {
                ["type"] = "number", ["minimum"] = (double)float.MinValue, ["maximum"] = (double)float.MaxValue
            };
            if (type == typeof(decimal)) return new JObject
            {
                ["type"] = "number", ["minimum"] = decimal.MinValue, ["maximum"] = decimal.MaxValue
            };
            if (type.IsEnum) return new JObject
            {
                ["type"] = "string", ["enum"] = new JArray(Enum.GetNames(type).Select(resolver.GetResolvedPropertyName))
            };
            switch (resolver.ResolveContract(type))
            {
                case JsonArrayContract list:
                    return new JObject { ["type"] = "array", ["items"] = Shape(list.CollectionItemType) };
                case JsonDictionaryContract map:
                    return new JObject { ["type"] = "object", ["additionalProperties"] = Shape(map.DictionaryValueType) };
                case JsonObjectContract obj:
                    if (!definitions.ContainsKey(type.Name))
                    {
                        definitions.Add(type.Name, new JObject());
                        definitions[type.Name] = ObjectShape(obj);
                    }
                    return new JObject { ["$ref"] = "#/definitions/" + type.Name };
                default:
                    throw new NotSupportedException(type.FullName);
            }
        }
    }
}
