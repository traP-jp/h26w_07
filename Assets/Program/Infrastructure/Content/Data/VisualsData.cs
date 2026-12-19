using System;
using System.Collections.Generic;
using System.ComponentModel;
using Newtonsoft.Json;

namespace Hackathon26Win07.Infrastructure.Content
{
    public sealed class OrdinalMap<T> : SortedDictionary<string, T>
    {
        public OrdinalMap() : base(StringComparer.Ordinal) { }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class VisualsData
    {
        [JsonProperty("$schema")]
        public string Schema { get; set; }
        public StageData Stage { get; set; }
        public OrdinalMap<SlotData> Field { get; set; }
        public OrdinalMap<OrdinalMap<SlotData>> Dish { get; set; }
        public OrdinalMap<SlotData> Kitchen { get; set; }
        public OrdinalMap<SlotData> Hazard { get; set; }
        public OrdinalMap<SlotData> Effect { get; set; }
        public OrdinalMap<SlotData> Character { get; set; }
        public OrdinalMap<SlotData> Customer { get; set; }
        public OrdinalMap<SlotData> Ui { get; set; }
        public OrdinalMap<SlotData> Title { get; set; }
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
}
