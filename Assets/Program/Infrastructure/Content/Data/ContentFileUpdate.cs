using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Hackathon26Win07.Infrastructure.Content
{
    internal static class ContentFileUpdate
    {
        // 同じディレクトリを更新する処理だけを排他する。別プロセスからの実行も待たずに失敗させる。
        internal static FileStream AcquireWriter(string directory)
        {
            var path = Path.Combine(directory, ".content-write.lock");
            try
            {
                return new FileStream(path, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, 1, FileOptions.DeleteOnClose);
            }
            catch (IOException error) when (File.Exists(path))
            {
                throw new IOException("制作データの書き込みロックがあります。保存・整形が実行中なら終了を待ってください。" +
                    $"強制終了後に残った場合は、書き込み中の処理がないことを確認してから次のファイルだけを削除してください。{path}", error);
            }
        }

        // 変更分を同じディレクトリに書き出してから1件ずつ差し替える。
        // Unity の取り込み対象にならないよう、一時ファイルと退避先は . で始める。
        internal static void Write(string directory, IReadOnlyDictionary<string, byte[]> original,
            IReadOnlyDictionary<string, byte[]> candidate, IReadOnlyList<string> changed,
            Action<string, string, string> replace)
        {
            using var writer = AcquireWriter(directory);
            var suffix = Guid.NewGuid().ToString("N");
            string PathOf(string file) => Path.Combine(directory, file);
            string Temporary(string file) => PathOf($".{file}.{suffix}.tmp");
            string Backup(string file) => PathOf($".{file}.{suffix}.bak");
            void CheckUnchanged(string file)
            {
                if (!original[file].SequenceEqual(File.ReadAllBytes(PathOf(file))))
                    throw new IOException($"{file} が外部で変更されました。読み込み直してください");
            }

            int applied = 0;
            string replacing = null;
            try
            {
                foreach (var file in changed)
                    File.WriteAllBytes(Temporary(file), candidate[file]);

                // 今回書かないファイルも候補の検証に使っている。
                foreach (var file in ContentFiles.All)
                    CheckUnchanged(file);
                foreach (var file in changed)
                {
                    CheckUnchanged(file);
                    replacing = file;
                    replace(Temporary(file), PathOf(file), Backup(file));
                    replacing = null;
                    applied++;
                    // 直前の検査と置換の間の外部変更も、実際に退避したバイト列で検出する。
                    if (!original[file].SequenceEqual(File.ReadAllBytes(Backup(file))))
                        throw new IOException($"{file} が差し替え直前に外部で変更されました。読み込み直してください");
                }
                foreach (var file in ContentFiles.All)
                    if (!candidate[file].SequenceEqual(File.ReadAllBytes(PathOf(file))))
                        throw new IOException($"{file} の保存内容が一致しません");
            }
            catch (Exception cause)
            {
                var errors = new List<Exception> { cause };
                // ReplaceFile が元ファイルを退避した後に失敗する場合がある。
                // Move は保存先が再作成されていれば失敗し、外部の変更と退避データを両方残す。
                if (replacing != null && File.Exists(Backup(replacing)))
                {
                    // 候補が既に保存先に移った場合は、このファイルも下の照合と復元に含める。
                    if (!File.Exists(Temporary(replacing)) && File.Exists(PathOf(replacing)))
                        applied++;
                    else
                    {
                        try
                        {
                            File.Move(Backup(replacing), PathOf(replacing));
                        }
                        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                        {
                            errors.Add(new IOException($"{replacing} を復元できません。{error.Message}。退避先: {Backup(replacing)}", error));
                        }
                    }
                }
                for (int i = applied - 1; i >= 0; --i)
                {
                    string file = changed[i];
                    var displaced = Backup(file) + ".during-restore";
                    try
                    {
                        if (!candidate[file].SequenceEqual(File.ReadAllBytes(PathOf(file))))
                            throw new IOException("差し替え後の外部変更は上書きしません");
                        // 復元前の検査と置換の間にも外部変更が入り得る。自分の候補と確認できた分だけ消す。
                        replace(Backup(file), PathOf(file), displaced);
                        if (!candidate[file].SequenceEqual(File.ReadAllBytes(displaced)))
                            throw new IOException("復元中に外部変更がありました");
                        DeleteTemporary(displaced);
                    }
                    catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                    {
                        // 復元中にも退避直後・設置直後の失敗がある。外部変更を含み得る両方を保全する。
                        var remaining = new[] { Backup(file), displaced }.Where(File.Exists).ToArray();
                        var detail = remaining.Length == 0 ? "退避先を確認できません" : "退避先: " + string.Join("、", remaining);
                        errors.Add(new IOException($"{file} の復元時に問題がありました。{error.Message}。{detail}", error));
                    }
                }
                if (errors.Count > 1)
                    throw new IOException(string.Join("\n", errors.Select(e => e.Message)), new AggregateException(errors));
                throw;
            }
            finally
            {
                foreach (var file in changed)
                    DeleteTemporary(Temporary(file));
            }
            foreach (var file in changed)
                DeleteTemporary(Backup(file));
        }

        // 書き込みの成否と後片付けの成否を混同しない。
        static void DeleteTemporary(string path)
        {
            try { File.Delete(path); }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                try { Console.Error.WriteLine($"一時ファイルを削除できません: {path}。{error.Message}"); }
                catch (IOException) { } // 警告の出力失敗で保存結果を変えない。
            }
        }
    }
}
