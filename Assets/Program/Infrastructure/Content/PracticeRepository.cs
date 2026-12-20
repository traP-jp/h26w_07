using System;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using UnityEngine;

namespace Hackathon26Win07.Infrastructure.Content
{
    // タイトルで検証した1回分だけを Game に渡す。通常開始時はファイルを読まない。
    public sealed class PracticeRepository : IPracticeEntry
    {
        PracticeLesson prepared;
        public PracticeRequest Request { get; }

        public PracticeRepository()
        {
            Request = new PracticeRequest(() =>
            {
                prepared = null;
                prepared = Load();
            });
        }

        public PracticeLesson Consume()
        {
            if (!Request.Pending) return null;
            Request.Pending = false;
            var lesson = prepared;
            prepared = null;
            return lesson ?? throw new InvalidOperationException("Missing validated practice data");
        }

        static string Read(string file)
        {
            var asset = Resources.Load<TextAsset>("Tutorial/" + file);
            if (asset == null) throw new FormatException("Tutorial/" + file);
            return asset.text;
        }

        public static PracticeLesson Load() => Parse(Read("scenario"));

        public static PracticeLesson Parse(string json)
        {
            var balance = Resources.Load<TextAsset>("balance");
            if (balance == null) throw new FormatException(ContentFiles.Balance);
            var data = ContentData.Parse<BalanceData>(ContentFiles.Balance, balance.bytes);
            return PracticeDataReader.Parse(json, Read("lines.ja"), data.Core.Dishes);
        }
    }
}
