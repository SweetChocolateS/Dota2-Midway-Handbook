using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace MidwayAtlas
{
    internal sealed class CollectionStore
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private readonly string directory;
        private HashSet<string> lastView;

        public string Error { get; private set; }

        public CollectionStore(string directory)
        {
            this.directory = directory;
        }

        public HashSet<string> Load()
        {
            return Access(delegate(string file)
            {
                bool damaged, backupDamaged;
                var ids = Read(file, out damaged);
                if (ids == null)
                {
                    ids = Read(file + ".bak", out backupDamaged);
                    if (ids != null)
                    {
                        // A readable backup still supplies the user's progress on a read-only drive.
                        try { Publish(file, Serialize(ids), null); }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                        catch (SecurityException) { }
                    }
                    else if (damaged || backupDamaged)
                        throw new InvalidDataException("收藏文件已损坏，未找到可以读取的备份。");
                    else
                        ids = NewSet();
                }
                lastView = NewSet(ids);
                return ids;
            }, NewSet(), "读取");
        }

        public bool Save(IEnumerable<string> ids)
        {
            return Access(delegate(string file)
            {
                if (ids == null) throw new ArgumentNullException("ids");
                var requested = NewSet(ids);
                if (requested.Any(string.IsNullOrWhiteSpace))
                    throw new InvalidDataException("收藏中含有空白物品编号，无法保存。");

                bool damaged;
                var primary = Read(file, out damaged);
                var backup = primary == null ? Read(file + ".bak", out damaged) : null;
                var result = requested;
                if (lastView != null)
                {
                    // Retain changes made by another window since this one last read or saved.
                    result = NewSet(primary ?? backup ?? lastView);
                    result.ExceptWith(lastView.Except(requested));
                    result.UnionWith(requested.Except(lastView));
                }

                if (primary == null || !primary.SetEquals(result))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    var bytes = Serialize(result);
                    // Seed a recoverable copy even for the very first save. Never rotate a damaged primary.
                    if (primary == null && backup == null) Publish(file + ".bak", bytes, null);
                    Publish(file, bytes, primary == null ? null : file + ".bak");
                }
                lastView = requested;
                return true;
            }, false, "保存");
        }

        private T Access<T>(Func<string, T> operation, T fallback, string verb)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(directory) || File.Exists(directory))
                    throw new ArgumentException("directory");
                string file = Path.GetFullPath(Path.Combine(directory, "collection.json"));
                string key;
                using (var hash = SHA256.Create())
                    key = BitConverter.ToString(hash.ComputeHash(Utf8.GetBytes(file.ToUpperInvariant())));
                using (var gate = new Mutex(false, @"Local\MidwayAtlas.Collection." + key))
                {
                    try
                    {
                        if (!gate.WaitOne(1000))
                            throw new TimeoutException("其他窗口正在保存收藏，请稍后重试。");
                    }
                    catch (AbandonedMutexException) { } // Windows has granted this caller ownership.
                    try
                    {
                        T result = operation(file);
                        Error = null;
                        return result;
                    }
                    finally { gate.ReleaseMutex(); }
                }
            }
            catch (InvalidDataException ex) { Error = ex.Message; }
            catch (TimeoutException ex) { Error = ex.Message; }
            catch (UnauthorizedAccessException) { Error = "没有权限" + verb + "收藏，请检查收藏目录的访问权限。"; }
            catch (SecurityException) { Error = "系统阻止了对收藏目录的访问。"; }
            catch (IOException) { Error = "无法" + verb + "收藏，请检查磁盘空间或文件占用情况后重试。"; }
            catch (ArgumentException) { Error = "收藏目录或物品编号无效。"; }
            catch (NotSupportedException) { Error = "收藏目录的路径或文件系统不受支持。"; }
            return fallback;
        }

        private static HashSet<string> NewSet(IEnumerable<string> ids = null)
        {
            return ids == null ? new HashSet<string>(StringComparer.Ordinal)
                               : new HashSet<string>(ids, StringComparer.Ordinal);
        }

        private static HashSet<string> Read(string path, out bool damaged)
        {
            damaged = false;
            string json;
            try { json = File.ReadAllText(path, Utf8); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (DecoderFallbackException) { damaged = true; return null; }

            try
            {
                var array = new JavaScriptSerializer().DeserializeObject(json) as object[];
                if (array != null && array.All(value => value is string && !string.IsNullOrWhiteSpace((string)value)))
                    return NewSet(array.Cast<string>());
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (FormatException) { }
            catch (OverflowException) { }
            damaged = true;
            return null;
        }

        private static byte[] Serialize(IEnumerable<string> ids)
        {
            string json = new JavaScriptSerializer().Serialize(ids.OrderBy(id => id, StringComparer.Ordinal).ToArray());
            return Utf8.GetBytes(json);
        }

        private static void Publish(string file, byte[] bytes, string backup)
        {
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    output.Write(bytes, 0, bytes.Length);
                    output.Flush(true);
                }
                if (File.Exists(file)) File.Replace(temp, file, backup);
                else File.Move(temp, file);
            }
            finally
            {
                try { File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (SecurityException) { }
            }
        }
    }
}
