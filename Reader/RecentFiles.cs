using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
namespace XiaoGong
{
    internal sealed class RecentFiles
    {
        const int Limit = 10;
        readonly string storagePath;
        readonly List<string> paths = new List<string>();
        public string[] Paths { get { return paths.ToArray(); } }
        public RecentFiles(string path)
        {
            storagePath = path;
            try
            {
                if (!File.Exists(path)) return;
                using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 65536 }))
                {
                    var xml = XDocument.Load(reader);
                    foreach (var entry in xml.Root.Elements("File"))
                    {
                        string full = Normalize(entry.Value);
                        if (full != null && !paths.Contains(full, StringComparer.OrdinalIgnoreCase)) paths.Add(full);
                        if (paths.Count == Limit) break;
                    }
                }
            }
            catch (IOException) { paths.Clear(); }
            catch (UnauthorizedAccessException) { paths.Clear(); }
            catch (XmlException) { paths.Clear(); }
        }
        static string Normalize(string path)
        {
            try { return String.Equals(Path.GetExtension(path), ".vsdx", StringComparison.OrdinalIgnoreCase) ? Path.GetFullPath(path) : null; }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (PathTooLongException) { return null; }
        }
        public void Add(string path)
        {
            string full = Normalize(path); if (full == null) return;
            paths.RemoveAll(p => String.Equals(p, full, StringComparison.OrdinalIgnoreCase));
            paths.Insert(0, full); if (paths.Count > Limit) paths.RemoveRange(Limit, paths.Count - Limit);
            Save();
        }
        public void Clear() { paths.Clear(); Save(); }
        void Save()
        {
            string temp = null;
            try
            {
                string full = Path.GetFullPath(storagePath); Directory.CreateDirectory(Path.GetDirectoryName(full));
                temp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
                new XDocument(new XElement("RecentFiles", paths.Select(p => new XElement("File", p)))).Save(temp);
                if (File.Exists(full)) File.Replace(temp, full, null); else File.Move(temp, full);
            }
            // An unwritable settings folder must not prevent opening a document.
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            finally
            {
                try { if (temp != null && File.Exists(temp)) File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
