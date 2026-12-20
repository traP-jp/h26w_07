using System;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace Hackathon26Win07.Infrastructure.Content
{
    // 検証と変換は同じバイト列を使う。ファイルごとに Resources を読み直さない。
    public sealed class ContentData
    {
        public BalanceData Balance { get; }
        public VisualsData Visuals { get; }
        public TextData Text { get; }

        ContentData(BalanceData balance, VisualsData visuals, TextData text)
        {
            Balance = balance;
            Visuals = visuals;
            Text = text;
        }

        public static ContentData Read(Func<string, byte[]> readFile)
        {
            var bytes = ContentFiles.All.ToDictionary(file => file, readFile, StringComparer.Ordinal);
            foreach (var issue in ContentValidator.Validate(file => bytes[file]))
            {
                // 準備中の CI が警告としているファイル欠落も、実行時は読み込みエラーにする。
                if (issue.Severity == ContentSeverity.Error || issue.Code == "missing-file")
                    throw new InvalidDataException($"{issue.File}:{issue.Line} {issue.Message}");
            }

            return new ContentData(
                Parse<BalanceData>(ContentFiles.Balance, bytes[ContentFiles.Balance]),
                Parse<VisualsData>(ContentFiles.Visuals, bytes[ContentFiles.Visuals]),
                Parse<TextData>(ContentFiles.Text, bytes[ContentFiles.Text]));
        }

        internal static T Parse<T>(string file, byte[] bytes)
        {
            try
            {
                using var text = new StreamReader(new MemoryStream(bytes), Encoding.UTF8);
                using var reader = new JsonTextReader(text)
                {
                    DateParseHandling = DateParseHandling.None,
                    FloatParseHandling = FloatParseHandling.Decimal
                };
                var json = JObject.Load(reader, new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                });
                var names = new CamelCaseNamingStrategy();
                var resolver = new DefaultContractResolver { NamingStrategy = names };
                var serializer = new JsonSerializer
                {
                    ContractResolver = resolver,
                    MissingMemberHandling = MissingMemberHandling.Error,
                    MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
                    ObjectCreationHandling = ObjectCreationHandling.Replace,
                    Converters = { new StringEnumConverter(names, allowIntegerValues: false), new DishSlotsConverter() }
                };
                CheckTypes(file, json, typeof(T), resolver);
                return json.ToObject<T>(serializer);
            }
            catch (JsonException ex)
            {
                string key = ex switch
                {
                    JsonSerializationException error => error.Path,
                    JsonReaderException error => error.Path,
                    _ => null
                };
                throw ContentIssue.Invalid(key, $"{file}: {ex.Message}", ex);
            }
        }

        // Newtonsoft は数値に見える文字列や、小数から整数への丸めも受け入れる。
        // DTO の宣言から読み取り時の型と正確なキー名を確認し、誤変換を防ぐ。
        static void CheckTypes(string file, JToken token, Type type, DefaultContractResolver resolver)
        {
            switch (resolver.ResolveContract(type))
            {
                case JsonObjectContract obj when token is JObject fields:
                    foreach (var member in obj.Properties)
                    {
                        var rule = member.IsRequiredSpecified ? member.Required : obj.ItemRequired ?? Required.Default;
                        if (!member.Ignored && (rule == Required.Always || rule == Required.AllowNull) &&
                            !fields.ContainsKey(member.PropertyName))
                        {
                            var path = string.IsNullOrEmpty(token.Path) ? member.PropertyName : $"{token.Path}.{member.PropertyName}";
                            throw ContentIssue.Invalid(path, $"{file}: {path} がありません");
                        }
                    }
                    foreach (var field in fields.Properties())
                    {
                        var property = obj.Properties.GetProperty(field.Name, StringComparison.Ordinal);
                        if (property == null)
                            throw ContentIssue.Invalid(field.Path, $"{file}: {field.Path} は未定義のキーです");
                        if (field.Value.Type == JTokenType.Null && property.Required == Required.AllowNull)
                            continue;
                        CheckTypes(file, field.Value, property.PropertyType, resolver);
                    }
                    return;
                case JsonDictionaryContract map when token is JObject entries:
                    foreach (var entry in entries.Properties())
                    {
                        // dish の直下の plate だけは、状態の辞書ではなく皿のスロット1つ。
                        var valueType = type == typeof(DishSlots) && entry.Name == DishSlots.PlateKey
                            ? typeof(SlotData) : map.DictionaryValueType;
                        CheckTypes(file, entry.Value, valueType, resolver);
                    }
                    return;
                case JsonArrayContract list when token is JArray items:
                    foreach (var item in items)
                        CheckTypes(file, item, list.CollectionItemType, resolver);
                    return;
            }

            bool valid = token.Type switch
            {
                JTokenType.Integer => type == typeof(int) || type == typeof(float) || type == typeof(decimal),
                JTokenType.Float => type == typeof(float) || type == typeof(decimal),
                JTokenType.Boolean => type == typeof(bool),
                JTokenType.String => type == typeof(string) || (type.IsEnum &&
                    Enum.GetNames(type).Any(name => resolver.GetResolvedPropertyName(name) == (string)token)),
                _ => false
            };
            if (!valid) throw ContentIssue.Invalid(token.Path, $"{file}: {token.Path} は {type.Name} の値で指定します");
        }
    }
}
