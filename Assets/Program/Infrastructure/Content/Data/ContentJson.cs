using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace Hackathon26Win07.Infrastructure.Content
{
    // 制作データを決まった整形で書き出す（制作データ管理設計書 8.3）。整形のしかたはここだけで決める。
    // 読み込みは ContentData が行う。キー名と enum の書き方は、ContentData の読み方と揃える。
    // 使う側: Editor の保存（B05）、ContentTool の format（B13）
    public static class ContentJson
    {
        static readonly UTF8Encoding Utf8WithoutBom = new UTF8Encoding(false);

        static readonly JsonSerializer Serializer = CreateSerializer();

        static JsonSerializer CreateSerializer()
        {
            var names = new CamelCaseNamingStrategy();
            return new JsonSerializer
            {
                ContractResolver = new DeclarationOrderResolver { NamingStrategy = names },
                NullValueHandling = NullValueHandling.Include,
                Converters =
                {
                    new StringEnumConverter(names, allowIntegerValues: false),
                    new CanonicalNumberConverter()
                }
            };
        }

        // インデントは空白2つ、改行は LF、末尾に改行を1つ、1行に値を1つ
        public static string Format(object value)
        {
            var target = value ?? throw new ArgumentNullException(nameof(value));
            using (var text = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" })
            {
                using (var writer = new JsonTextWriter(text)
                {
                    Formatting = Formatting.Indented,
                    Indentation = 2,
                    IndentChar = ' '
                })
                {
                    Serializer.Serialize(writer, target);
                }
                return text + "\n";
            }
        }

        // ファイルに書くバイト列（UTF-8、BOM なし）
        public static byte[] ToBytes(object value)
        {
            return Utf8WithoutBom.GetBytes(Format(value));
        }

        // directory の3ファイルを読み、整形し直す。中身が変わるファイルだけを書き込み、その名前を返す。
        // 読めない・検証でエラーになるときは InvalidDataException を投げ、どのファイルも書き込まない。
        public static IReadOnlyList<string> FormatDirectory(string directory)
        {
            var read = ContentFiles.ReadFrom(directory);
            var data = ContentData.Read(read);
            var formatted = new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                [ContentFiles.Balance] = ToBytes(data.Balance),
                [ContentFiles.Visuals] = ToBytes(data.Visuals),
                [ContentFiles.Text] = ToBytes(data.Text)
            };

            var changed = ContentFiles.All
                .Where(file => !read(file).AsSpan().SequenceEqual(formatted[file]))
                .ToList();
            foreach (var file in changed)
                File.WriteAllBytes(Path.Combine(directory, file), formatted[file]);
            return changed;
        }

        // キーを DTO の宣言順に並べる。Newtonsoft の既定の順はリフレクションの順で、保証がない
        sealed class DeclarationOrderResolver : DefaultContractResolver
        {
            protected override IList<JsonProperty> CreateProperties(Type type, MemberSerialization memberSerialization)
            {
                return base.CreateProperties(type, memberSerialization)
                    .OrderBy(property => DeclarationIndex(type, property.UnderlyingName))
                    .ToList();
            }

            static int DeclarationIndex(Type type, string name)
            {
                var member = type.GetMember(name, BindingFlags.Public | BindingFlags.Instance).FirstOrDefault();
                return member?.MetadataToken ?? int.MaxValue;
            }
        }

        // 整数の値は「180.0」ではなく「180」、decimal の末尾の0は書かない（2.50 → 2.5）
        sealed class CanonicalNumberConverter : JsonConverter
        {
            public override bool CanRead => false;

            public override bool CanConvert(Type objectType)
            {
                return objectType == typeof(float) || objectType == typeof(double) || objectType == typeof(decimal);
            }

            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                switch (value)
                {
                    case decimal number:
                        // 1.000…m で割ると、値を変えずに末尾の0を落とせる
                        var normalized = number / 1.0000000000000000000000000000m;
                        writer.WriteRawValue(normalized.ToString(CultureInfo.InvariantCulture));
                        return;
                    case float number:
                        WriteBinary(writer, number);
                        return;
                    case double number:
                        WriteBinary(writer, number);
                        return;
                    default:
                        throw new JsonSerializationException($"数値ではない値 {value} を書こうとした");
                }
            }

            static void WriteBinary(JsonWriter writer, float number)
            {
                if (!IsIntegral(number))
                    writer.WriteValue(number);
                else if (Math.Abs(number) < LongLimit)
                    writer.WriteRawValue(((long)number).ToString(CultureInfo.InvariantCulture));
                else
                    writer.WriteRawValue(number.ToString("R", CultureInfo.InvariantCulture));
            }

            static void WriteBinary(JsonWriter writer, double number)
            {
                if (!IsIntegral(number))
                    writer.WriteValue(number);
                else if (Math.Abs(number) < LongLimit)
                    writer.WriteRawValue(((long)number).ToString(CultureInfo.InvariantCulture));
                else
                    writer.WriteRawValue(number.ToString("R", CultureInfo.InvariantCulture));
            }

            // long に収まる整数は数字で、収まらない整数は指数表記（1E+20）で書く。どちらも小数点を付けない
            const double LongLimit = 9.2e18;

            static bool IsIntegral(double number)
            {
                if (double.IsNaN(number) || double.IsInfinity(number))
                    throw new JsonSerializationException("NaN と無限大は JSON に書けない");
                return Math.Floor(number) == number;
            }

            public override object ReadJson(JsonReader reader, Type objectType, object existingValue,
                JsonSerializer serializer)
            {
                throw new NotSupportedException("読み込みは ContentData が行う");
            }
        }
    }
}
