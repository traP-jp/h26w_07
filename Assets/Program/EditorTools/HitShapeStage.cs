using System;
using System.IO;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // 保存済みの投影設定だけを使う。制作データが未納の間は D09 の検証用配置を使う。
    static class HitShapeStage
    {
        static StageProjection current = new StageProjection(new Vector2(12, 6),
            new Vector2(-6, -3), new Vector2(6, -3), new Vector2(4, 2), new Vector2(-4, 2), new Vector2(6, 3));

        static HitShapeStage() => EditorApplication.projectChanged += () => loaded = false;

        static bool loaded;
        public static StageProjection Current
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    TextAsset Read(string file) =>
                        AssetDatabase.LoadAssetAtPath<TextAsset>($"{ContentFiles.ResourcesDirectory}/{file}");
                    var balance = Read(ContentFiles.Balance);
                    var visuals = Read(ContentFiles.Visuals);
                    if (balance && visuals)
                        current = ReadStage(balance.text, visuals.text, current);
                }
                return current;
            }
        }

        internal static StageProjection ReadStage(string balance, string visuals, StageProjection previous)
        {
            try { return Parse(JObject.Parse(balance), JObject.Parse(visuals)); }
            catch (Exception ex) when (ex is JsonException || ex is ArgumentException ||
                ex is InvalidDataException || ex is OverflowException)
            {
                Debug.LogWarning($"判定形状の投影に前回の設定を使います。{ex.Message}");
                return previous;
            }
        }

        static StageProjection Parse(JObject rules, JObject stage)
        {
            float Number(JObject source, string key)
            {
                var value = source.SelectToken(key);
                if (value == null || !(value.Type == JTokenType.Float || value.Type == JTokenType.Integer))
                    throw new InvalidDataException($"{key} を数値で指定してください。");
                return (float)value;
            }

            Vector2 Pair(string key)
            {
                string path = $"stage.{key}";
                if (stage.SelectToken(path) is not JArray pair || pair.Count != 2)
                    throw new InvalidDataException($"{path} は2要素の座標で指定してください。");
                return new Vector2(Number(stage, $"{path}[0]"), Number(stage, $"{path}[1]"));
            }

            var board = new Vector2(Number(rules, "core.board.width"), Number(rules, "core.board.depth"));
            return new StageProjection(board, Pair("corners.frontLeft"), Pair("corners.frontRight"),
                Pair("corners.backRight"), Pair("corners.backLeft"), Pair("artAnchor"));
        }
    }
}
