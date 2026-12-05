using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
namespace XiaoGong
{
    internal sealed class DiagramPage
    {
        public string Name, Part, Id, BackgroundId;
        public bool Background;
        public double Width = 8.27, Height = 11.69;
        public XDocument Xml;
        public XElement Sheet;
    }
    internal sealed class DiagramDocument
    {
        public static readonly XNamespace V = "http://schemas.microsoft.com/office/visio/2012/main";
        public readonly Dictionary<string, byte[]> Parts = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        public readonly List<DiagramPage> Pages = new List<DiagramPage>();
        public readonly Dictionary<string, XElement> Masters = new Dictionary<string, XElement>();
        public readonly Dictionary<string, XElement> Styles = new Dictionary<string, XElement>();
        readonly Dictionary<string, Dictionary<string, string>> relationshipCache = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        public string FileName;
        public readonly Dictionary<XDocument, string> XmlParts = new Dictionary<XDocument, string>();
        public static XDocument ReadXml(byte[] bytes)
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 32 * 1024 * 1024 };
            using (var stream = new MemoryStream(bytes))
            using (var reader = XmlReader.Create(stream, settings)) return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        public XDocument Xml(string part)
        {
            byte[] data;
            if (!Parts.TryGetValue(part, out data)) return null;
            var xml = ReadXml(data); if (!part.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)) XmlParts[xml] = part; return xml;
        }
        public Dictionary<string, string> Relationships(string part)
        {
            Dictionary<string, string> cached;
            if (relationshipCache.TryGetValue(part, out cached)) return cached;
            int slash = part.LastIndexOf('/');
            string directory = slash < 0 ? "" : part.Substring(0, slash + 1);
            var xml = Xml(directory + "_rels/" + part.Substring(slash + 1) + ".rels");
            var result = new Dictionary<string, string>();
            relationshipCache[part] = result;
            if (xml == null) return result;
            foreach (var rel in xml.Root.Elements())
            {
                if ((string)rel.Attribute("TargetMode") == "External") continue;
                string id = (string)rel.Attribute("Id"), target = (string)rel.Attribute("Target");
                if (id == null || target == null) continue;
                var uri = new Uri(new Uri("http://package/" + part), target);
                if (uri.Host != "package") continue;
                result[id] = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
            }
            return result;
        }
        public static string RelId(XElement node)
        {
            var rel = node.Element(V + "Rel");
            return rel == null ? "" : (string)rel.Attribute(XName.Get("id", "http://schemas.openxmlformats.org/officeDocument/2006/relationships")) ?? "";
        }
        public static DiagramDocument Load(string path)
        {
            if (!String.Equals(Path.GetExtension(path), ".vsdx", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("请选择 .vsdx 文件；旧版 .vs 文件请先用 Visio 转换。");
            var doc = new DiagramDocument { FileName = path };
            using (var file = File.OpenRead(path))
            using (var zip = new ZipArchive(file, ZipArchiveMode.Read))
            {
                if (zip.Entries.Count > 20000) throw new InvalidDataException("文件包含过多压缩项。");
                long total = 0;
                foreach (var entry in zip.Entries)
                {
                    if (entry.FullName.EndsWith("/")) continue;
                    total += entry.Length;
                    if (entry.Length > 64 * 1024 * 1024 || total > 256 * 1024 * 1024) throw new InvalidDataException("文件解压后超过阅读器的 256 MB 限制。");
                    if (doc.Parts.ContainsKey(entry.FullName)) throw new InvalidDataException("文件包含重复的压缩项。");
                    using (var stream = entry.Open())
                    using (var memory = new MemoryStream()) { stream.CopyTo(memory); doc.Parts.Add(entry.FullName, memory.ToArray()); }
                }
            }
            var document = doc.Xml("visio/document.xml");
            if (document != null)
                foreach (var style in document.Descendants(V + "StyleSheet")) doc.Styles[(string)style.Attribute("ID")] = style;
            var masters = doc.Xml("visio/masters/masters.xml");
            var masterRels = doc.Relationships("visio/masters/masters.xml");
            if (masters != null)
                foreach (var master in masters.Root.Elements(V + "Master"))
                {
                    string part;
                    if (masterRels.TryGetValue(RelId(master), out part))
                    {
                        var content = doc.Xml(part);
                        if (content != null) doc.Masters[(string)master.Attribute("ID")] = content.Root;
                    }
                }
            var pages = doc.Xml("visio/pages/pages.xml");
            if (pages == null) throw new InvalidDataException("未找到 Visio 页面目录，文件可能损坏或不是 VSDX。");
            var pageRels = doc.Relationships("visio/pages/pages.xml");
            foreach (var page in pages.Root.Elements(V + "Page"))
            {
                string part;
                if (!pageRels.TryGetValue(RelId(page), out part)) throw new InvalidDataException("页面关系缺失。");
                var xml = doc.Xml(part);
                if (xml == null) throw new InvalidDataException("页面内容缺失：" + part);
                var item = new DiagramPage { Name = (string)page.Attribute("Name") ?? (string)page.Attribute("NameU") ?? "页面", Part = part, Xml = xml,
                    Id = (string)page.Attribute("ID"), Background = (string)page.Attribute("Background") == "1", BackgroundId = (string)page.Attribute("BackPage"), Sheet = page.Element(V + "PageSheet") };
                item.Width = Number(Cell(item.Sheet, "PageWidth"), 8.27);
                item.Height = Number(Cell(item.Sheet, "PageHeight"), 11.69);
                if (item.Width <= 0 || item.Height <= 0 || item.Width > 1000 || item.Height > 1000) throw new InvalidDataException("页面尺寸不受支持。");
                doc.Pages.Add(item);
            }
            if (doc.Pages.Count == 0) throw new InvalidDataException("文件不包含页面。");
            return doc;
        }
        public static string Cell(XElement element, string name)
        {
            if (element == null) return null;
            var cell = element.Elements(V + "Cell").FirstOrDefault(e => (string)e.Attribute("N") == name);
            string value = cell == null ? null : (string)cell.Attribute("V");
            return value == "Inh" ? null : value;
        }
        public static double Number(string value, double fallback)
        {
            double number;
            return Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && !Double.IsNaN(number) && !Double.IsInfinity(number) ? number : fallback;
        }
        public static void SetCell(XElement shape, string name, double value)
        {
            var cell = shape.Elements(V + "Cell").FirstOrDefault(e => (string)e.Attribute("N") == name);
            if (cell == null) { cell = new XElement(V + "Cell", new XAttribute("N", name)); shape.AddFirst(cell); }
            cell.SetAttributeValue("V", value.ToString("R", CultureInfo.InvariantCulture));
            var formula = cell.Attribute("F"); if (formula != null) formula.Remove();
        }
        public XElement Template(XElement shape, XElement parentMaster)
        {
            string masterId = (string)shape.Attribute("Master");
            XElement master;
            if (masterId != null && Masters.TryGetValue(masterId, out master)) parentMaster = master;
            if (parentMaster == null) return null;
            string id = (string)shape.Attribute("MasterShape");
            if (masterId == null && id == null) return null;
            return id == null ? parentMaster.Descendants(V + "Shape").FirstOrDefault() : parentMaster.DescendantsAndSelf(V + "Shape").FirstOrDefault(s => (string)s.Attribute("ID") == id);
        }
        public string Value(XElement shape, XElement template, string name, string styleKind)
        {
            string value = Cell(shape, name) ?? Cell(template, name);
            if (value != null) return value;
            string id = (string)shape.Attribute(styleKind) ?? (template == null ? null : (string)template.Attribute(styleKind));
            var visited = new HashSet<string>();
            XElement style;
            while (id != null && visited.Add(id) && Styles.TryGetValue(id, out style))
            {
                value = Cell(style, name);
                if (value != null) return value;
                id = (string)style.Attribute(styleKind);
            }
            return null;
        }
        public void Save(string path)
        {
            string full = Path.GetFullPath(path), temp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var changed = Pages.ToDictionary(p => p.Part, p => p.Xml, StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
                {
                    foreach (var part in Parts)
                    {
                        var entry = zip.CreateEntry(part.Key, CompressionLevel.Optimal);
                        using (var output = entry.Open())
                        {
                            XDocument xml;
                            if (changed.TryGetValue(part.Key, out xml)) xml.Save(output, SaveOptions.DisableFormatting);
                            else output.Write(part.Value, 0, part.Value.Length);
                        }
                    }
                }
                if (File.Exists(full)) File.Replace(temp, full, null);
                else File.Move(temp, full);
                FileName = full;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
