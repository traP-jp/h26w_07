using System;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // Edit モードで使う投影。編集中の制作データ（未保存の変更を含む）の調理台の大きさと四隅・作画の基準点から作る（制作データ管理設計書 13.2）
    static class EditorStage
    {
        // 制作データを読めないときに使う、D09 3章の検証用の台形（幅12・奥行き6）
        static readonly StageProjection Fallback = new StageProjection(new Vector2(12f, 6f),
            new Vector2(-6f, -3f), new Vector2(6f, -3f), new Vector2(4f, 2f), new Vector2(-4f, 2f), new Vector2(6f, 3f));

        // 今の投影。作れなければ仮の台形を返し、problem に理由を入れる
        public static StageProjection Current(out string problem)
        {
            var data = ContentStore.Current;
            if (data == null)
            {
                problem = $"制作データを読めないので、D09 の仮の四隅で表示しています: {ContentStore.LoadError}";
                return Fallback;
            }
            if (TryCreate(data.Balance.Core.Board, data.Visuals.Stage, out var projection, out var error))
            {
                problem = null;
                return projection;
            }
            problem = $"調理台の四隅か作画の基準点が不正なので、D09 の仮の四隅で表示しています: {error}";
            return Fallback;
        }

        public static bool TryCreate(BoardData board, StageData stage, out StageProjection projection, out string error)
        {
            try
            {
                projection = new StageProjection(new Vector2(board.Width, board.Depth),
                    Pair(stage.Corners.FrontLeft), Pair(stage.Corners.FrontRight),
                    Pair(stage.Corners.BackRight), Pair(stage.Corners.BackLeft), Pair(stage.ArtAnchor),
                    stage.DistortionPct / 100f);
                error = null;
                return true;
            }
            catch (ArgumentException e)
            {
                projection = null;
                error = e.Message;
                return false;
            }
        }

        public static Vector2 Pair(float[] values)
        {
            if (values == null || values.Length != 2) throw new ArgumentException("座標は2つの数で書く");
            return new Vector2(values[0], values[1]);
        }

        // 0.01 単位に丸める（制作データ管理設計書 13.6）
        public static float Round(float value) => Mathf.Round(value * 100f) / 100f;
    }
}
