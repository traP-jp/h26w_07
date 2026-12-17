using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Hackathon26Win07.Infrastructure.Content
{
    internal static class ContentFileUpdate
    {
        // 変更分を同じディレクトリに書き出してから1件ずつ差し替える。
        // Unity の取り込み対象にならないよう、一時ファイルと退避先は . で始める。
        internal static void Write(string directory, IReadOnlyDictionary<string, byte[]> original,
            IReadOnlyDictionary<string, byte[]> candidate, IReadOnlyList<string> changed,
            Action<string, string, string> replace)
        {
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
                    replace(Temporary(file), PathOf(file), Backup(file));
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
                for (int i = applied - 1; i >= 0; --i)
                {
                    string file = changed[i];
                    var displaced = Backup(file) + ".during-restore";
                    var recovery = Backup(file);
                    try
                    {
                        if (!candidate[file].SequenceEqual(File.ReadAllBytes(PathOf(file))))
                            throw new IOException("差し替え後の外部変更は上書きしません");
                        // 復元前の検査と置換の間にも外部変更が入り得る。自分の候補と確認できた分だけ消す。
                        replace(Backup(file), PathOf(file), displaced);
                        recovery = displaced;
                        if (!candidate[file].SequenceEqual(File.ReadAllBytes(displaced)))
                            throw new IOException("復元中に外部変更がありました");
                        DeleteTemporary(displaced);
                    }
                    catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                    {
                        // 他のファイルの復旧を続け、人が戻せるよう元のバイト列は残す。
                        errors.Add(new IOException($"{file} の復元時に問題がありました。{error.Message}。退避先: {recovery}", error));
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
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
