using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Game.Core;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeII
{
    // 調理台の上の配置（移動可能範囲・初期位置・受け渡し口とその判定形状）。Game のシーンに1つ置く（D09、制作データ管理設計書 11.5・13.6）。
    // 値は論理座標で持つ。Vector2 の x が左右 X、y が奥行き Z。GameObject の位置は使わない
    // （四隅を合わせ直しても配置が動かないように、ワールド座標から逆算しない）。
    // 営業開始時に Type II が ToRule() と ToShapeSet() で Core に渡す。編集は EditorTools の StageLayoutEditor が行う。
    [DisallowMultipleComponent]
    public sealed class StageLayout : MonoBehaviour
    {
        // 既定値は D09 2章の検証用の配置（幅12・奥行き6）。本番の値は W36 で調整する
        [Tooltip("鍋と火の移動可能範囲。へこみのない多角形の頂点を反時計回りに並べる")]
        [SerializeField] private List<Vector2> movableArea = new List<Vector2>
        {
            new Vector2(0.5f, 0.5f), new Vector2(11.5f, 0.5f), new Vector2(11.5f, 5.5f), new Vector2(0.5f, 5.5f)
        };

        [Tooltip("鍋の初期位置")]
        [SerializeField] private Vector2 potSpawn = new Vector2(5f, 3f);

        [Tooltip("火の初期位置")]
        [SerializeField] private Vector2 fireSpawn = new Vector2(7f, 3f);

        [Tooltip("受け渡し口の位置。前半が左の受け取り口、後半が右の納品口。各側は奥・中央・手前の順")]
        [SerializeField] private List<Vector2> ports = new List<Vector2>
        {
            new Vector2(0f, 5f), new Vector2(0f, 3f), new Vector2(0f, 1f),
            new Vector2(12f, 5f), new Vector2(12f, 3f), new Vector2(12f, 1f)
        };

        [Tooltip("受け渡し口の判定形状。どの受け渡し口も同じ形")]
        [SerializeField] private HitShapeData portShape = new HitShapeData
        {
            type = HitShapeType.Circle, radius = 0.25f, size = Vector2.one
        };

        [Tooltip("Game のシーンの鍋")]
        [SerializeField] private HitShapeAuthoring pot;

        [Tooltip("Game のシーンの火")]
        [SerializeField] private HitShapeAuthoring fire;

        [Tooltip("虫のプレハブ")]
        [SerializeField] private HitShapeAuthoring bugPrefab;

        [Tooltip("氷のプレハブ")]
        [SerializeField] private HitShapeAuthoring icePrefab;

        [Tooltip("油のプレハブ")]
        [SerializeField] private HitShapeAuthoring oilPrefab;

        public IReadOnlyList<Vector2> MovableArea => movableArea;
        public IReadOnlyList<Vector2> Ports => ports;

        public Vector2 PotSpawn
        {
            get => potSpawn;
            set => potSpawn = value;
        }

        public Vector2 FireSpawn
        {
            get => fireSpawn;
            set => fireSpawn = value;
        }

        public HitShapeData PortShape
        {
            get => portShape;
            set => portShape = value;
        }

        public void SetAreaVertex(int index, Vector2 value) => movableArea[index] = value;

        public void SetPort(int index, Vector2 value) => ports[index] = value;

        public LayoutRule ToRule()
        {
            var spawns = new Dictionary<string, Vec2>
            {
                [SpawnIds.Pot] = ToVec2(potSpawn),
                [SpawnIds.Fire] = ToVec2(fireSpawn)
            };
            return new LayoutRule(movableArea.Select(ToVec2), spawns, ports.Select(ToVec2));
        }

        // 参照先が未設定、または形が不正なら InvalidOperationException
        public HitShapeSet ToShapeSet()
        {
            HitShape From(HitShapeAuthoring authoring, string label)
            {
                if (authoring == null) throw new InvalidOperationException($"{name}: {label}の参照が未設定");
                return authoring.ToShape();
            }

            var port = portShape.ToShape();
            var problem = port.FindProblem();
            if (problem != null) throw new InvalidOperationException($"{name}: 受け渡し口の判定形状: {problem}");
            return new HitShapeSet(From(pot, "鍋"), From(fire, "火"), From(bugPrefab, "虫のプレハブ"),
                From(icePrefab, "氷のプレハブ"), From(oilPrefab, "油のプレハブ"), port);
        }

        public static Vec2 ToVec2(Vector2 value) => new Vec2(value.x, value.y);
    }
}
