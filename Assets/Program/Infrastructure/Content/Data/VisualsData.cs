using System;
using System.Collections.Generic;
using System.ComponentModel;
using Newtonsoft.Json;

namespace Hackathon26Win07.Infrastructure.Content
{
    public class OrdinalMap<T> : SortedDictionary<string, T>
    {
        public OrdinalMap() : base(StringComparer.Ordinal) { }
    }

    // dish は「料理 ID → 状態」の2段の辞書に、全料理共通の皿（dish.plate）を1つ加えたもの。
    // 皿は dish の直下の "plate" として書く。料理 ID に plate は使えない。
    public sealed class DishSlots : OrdinalMap<OrdinalMap<SlotData>>
    {
        internal const string PlateKey = "plate";

        // null は省略の意味（読み込み時に既定値で補い、JSON には書かない）。
        public SlotData Plate { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class VisualsData
    {
        [JsonProperty("$schema")]
        public string Schema { get; set; }
        public StageData Stage { get; set; }
        public OrdinalMap<SlotData> Field { get; set; }
        public DishSlots Dish { get; set; }
        public OrdinalMap<SlotData> Kitchen { get; set; }
        public OrdinalMap<SlotData> Hazard { get; set; }
        public OrdinalMap<SlotData> Effect { get; set; }
        public OrdinalMap<SlotData> Character { get; set; }
        // 書かなければ客なし。null はエラー。
        [Description("客の見た目の一覧（客 ID）。並べた客は customer に calm・happy・meh・angry の4枚が要る")]
        [JsonProperty(Required = Required.DisallowNull)]
        public string[] Customers { get; set; } = Array.Empty<string>();
        public OrdinalMap<SlotData> Customer { get; set; }
        public OrdinalMap<SlotData> Ui { get; set; }
        public OrdinalMap<SlotData> Title { get; set; }

        // Newtonsoft の決まった名前。客なし（空）は省略と同じ意味なので、皿（dish.plate）と同じく JSON に書かない。
        public bool ShouldSerializeCustomers() => Customers == null || Customers.Length > 0;
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class StageData
    {
        public CornersData Corners { get; set; }
        [Description("作画の基準点（論理座標の[x,z]）")]
        public float[] ArtAnchor { get; set; }
        // 書かなければ 100（計算どおり）。null はエラー。
        [Description("画像の歪みの強さ（%）。100で計算どおり、50で半分、0で歪めない（0〜100）")]
        [JsonProperty(Required = Required.DisallowNull)]
        public float DistortionPct { get; set; } = 100f;
        [Description("高さ0での影の濃さ（0〜1）")]
        public float ShadowOpacity { get; set; }
        [Description("影の消える高さ（ユニット）")]
        public float ShadowFadeElevation { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class CornersData
    {
        public float[] FrontLeft { get; set; }
        public float[] FrontRight { get; set; }
        public float[] BackRight { get; set; }
        public float[] BackLeft { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class SlotData
    {
        [Description("art/からの相対パス、未割当はnull")]
        [JsonProperty(Required = Required.AllowNull)]
        public string Image { get; set; }
        [Description("表示倍率")]
        public float Scale { get; set; }
        [Description("接地点（左下が[0,0]）")]
        public float[] Pivot { get; set; }
        [Description("重なり順の補正")]
        public int Order { get; set; }
        [Description("表示する高さ（ユニット）")]
        public float Elevation { get; set; }
        [Description("影を落とすか")]
        public bool Shadow { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class TextData
    {
        [JsonProperty("$schema")]
        public string Schema { get; set; }
        [Description("料理・工程の名前")]
        public OrdinalMap<string> Names { get; set; }
        [Description("UIの文言")]
        public OrdinalMap<string> Ui { get; set; }
        [Description("台詞の候補")]
        public OrdinalMap<string[]> Lines { get; set; }
    }

    // dish の直下の plate だけを SlotData として読み、ほかのキーは料理（状態の辞書）として読む。
    // JObject に読み直さないのは、エラーのパス（dish.plate.scale など）を変えないため。
    internal sealed class DishSlotsConverter : JsonConverter<DishSlots>
    {
        public override DishSlots ReadJson(JsonReader reader, Type objectType, DishSlots existingValue,
            bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null) return null;
            if (reader.TokenType != JsonToken.StartObject)
                throw new JsonSerializationException($"dish はオブジェクトで指定します（{reader.Path}）");
            var result = new DishSlots();
            while (reader.Read() && reader.TokenType == JsonToken.PropertyName)
            {
                string key = (string)reader.Value;
                reader.Read();
                if (key == DishSlots.PlateKey)
                    result.Plate = serializer.Deserialize<SlotData>(reader);
                else
                    result.Add(key, serializer.Deserialize<OrdinalMap<SlotData>>(reader));
            }
            return result;
        }

        public override void WriteJson(JsonWriter writer, DishSlots value, JsonSerializer serializer)
        {
            // 皿と料理 ID を合わせて文字コード順に並べる。皿が null なら書かない。
            var entries = new SortedDictionary<string, object>(StringComparer.Ordinal);
            foreach (var dish in value) entries.Add(dish.Key, dish.Value);
            if (value.Plate != null) entries.Add(DishSlots.PlateKey, value.Plate);
            writer.WriteStartObject();
            foreach (var entry in entries)
            {
                writer.WritePropertyName(entry.Key);
                serializer.Serialize(writer, entry.Value);
            }
            writer.WriteEndObject();
        }
    }
}
