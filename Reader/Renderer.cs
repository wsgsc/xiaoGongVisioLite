using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Xml.Linq;
using PathShape = System.Windows.Shapes.Path;
namespace XiaoGong
{
    internal sealed class ShapeView
    {
        public XElement Element, Template;
        public Canvas Visual;
        public double X, Y, Width, Height;
        public string Text;
        public bool Connected;
    }
    internal sealed class DiagramRenderer
    {
        static readonly XNamespace V = DiagramDocument.V;
        readonly DiagramDocument document;
        public readonly List<ShapeView> Shapes = new List<ShapeView>();
        public readonly HashSet<string> Warnings = new HashSet<string>();
        int count;
        public DiagramRenderer(DiagramDocument doc) { document = doc; }
        string Value(XElement s, XElement t, string n, string kind) { return document.Value(s, t, n, kind); }
        double Num(XElement s, XElement t, string n, double fallback) { return DiagramDocument.Number(Value(s, t, n, "LineStyle"), fallback); }
        static Brush BrushValue(string value, string fallback)
        {
            // Visio's indexed palette; theme colors use a neutral fallback.
            string[] palette = { "#000000", "#FFFFFF", "#FF0000", "#00FF00", "#0000FF", "#FFFF00", "#FF00FF", "#00FFFF", "#800000", "#008000", "#000080", "#808000", "#800080", "#008080", "#C0C0C0", "#808080" };
            int index;
            if (Int32.TryParse(value, out index) && index >= 0 && index < palette.Length) value = palette[index];
            try { var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(value ?? fallback); brush.Freeze(); return brush; }
            catch { return (SolidColorBrush)new BrushConverter().ConvertFromString(fallback); }
        }
        public Canvas Render(DiagramPage page)
        {
            Shapes.Clear(); Warnings.Clear(); count = 0;
            var paper = new Canvas { Width = page.Width * 96, Height = page.Height * 96, Background = Brushes.White, ClipToBounds = true };
            var world = new Canvas { RenderTransform = new MatrixTransform(96, 0, 0, -96, 0, page.Height * 96) };
            paper.Children.Add(world);
            RenderPage(page, world, new HashSet<string>(), true);
            return paper;
        }
        void RenderPage(DiagramPage page, Canvas world, HashSet<string> visited, bool editable)
        {
            if (!visited.Add(page.Id)) { Warnings.Add("背景页循环引用"); return; }
            var back = document.Pages.FirstOrDefault(p => p.Id == page.BackgroundId);
            if (back != null) RenderPage(back, world, visited, false);
            var shapes = page.Xml.Root.Element(V + "Shapes");
            if (shapes == null) return;
            var connected = new HashSet<string>();
            foreach (var c in page.Xml.Descendants(V + "Connect"))
            { connected.Add((string)c.Attribute("FromSheet") ?? ""); connected.Add((string)c.Attribute("ToSheet") ?? ""); }
            foreach (var shape in shapes.Elements(V + "Shape"))
            {
                var visual = RenderShape(shape, null, 0);
                if (visual == null) continue;
                world.Children.Add(visual.Visual);
                visual.Connected = shape.DescendantsAndSelf(V + "Shape").Any(s => connected.Contains((string)s.Attribute("ID")) || (string)s.Attribute("Type") == "Guide" || s.Elements(V + "Cell").Any(c => (string)c.Attribute("N") == "BeginX"));
                if (editable) { visual.Visual.Tag = visual; Shapes.Add(visual); }
            }
        }
        ShapeView RenderShape(XElement shape, XElement parentMaster, int depth)
        {
            if (++count > 30000 || depth > 48) throw new InvalidDataException("图形数量或嵌套深度超出支持范围。");
            if ((string)shape.Attribute("Del") == "1" || (string)shape.Attribute("Type") == "Guide") return null;
            var template = document.Template(shape, parentMaster);
            double w = Math.Max(.001, Math.Min(1000, Num(shape, template, "Width", 1))), h = Math.Max(.001, Math.Min(1000, Num(shape, template, "Height", .5)));
            double x = Num(shape, template, "PinX", w / 2), y = Num(shape, template, "PinY", h / 2);
            double lx = Num(shape, template, "LocPinX", w / 2), ly = Num(shape, template, "LocPinY", h / 2), angle = Num(shape, template, "Angle", 0);
            if (template != null)
            {
                if (DiagramDocument.Cell(shape, "LocPinX") == null) lx *= w / Math.Max(.001, Num(template, null, "Width", w));
                if (DiagramDocument.Cell(shape, "LocPinY") == null) ly *= h / Math.Max(.001, Num(template, null, "Height", h));
            }
            double cos = Math.Cos(angle), sin = Math.Sin(angle), fx = Num(shape, template, "FlipX", 0) == 1 ? -1 : 1, fy = Num(shape, template, "FlipY", 0) == 1 ? -1 : 1;
            var matrix = new Matrix(cos * fx, sin * fx, -sin * fy, cos * fy, 0, 0);
            matrix.OffsetX = x - matrix.M11 * lx - matrix.M21 * ly;
            matrix.OffsetY = y - matrix.M12 * lx - matrix.M22 * ly;
            var canvas = new Canvas { Width = w, Height = h, RenderTransform = new MatrixTransform(matrix) };
            var view = new ShapeView { Element = shape, Template = template, Visual = canvas, X = x, Y = y, Width = w, Height = h };
            var sections = shape.Elements(V + "Section").Where(s => (string)s.Attribute("N") == "Geometry").ToList();
            if (template != null)
                foreach (var inherited in template.Elements(V + "Section").Where(s => (string)s.Attribute("N") == "Geometry"))
                    if (!sections.Any(s => (string)s.Attribute("IX") == (string)inherited.Attribute("IX"))) sections.Add(inherited);
            foreach (var section in sections)
            {
                if ((string)section.Attribute("Del") == "1") continue;
                XElement inherited = template == null ? null : template.Elements(V + "Section").FirstOrDefault(s => (string)s.Attribute("N") == "Geometry" && (string)s.Attribute("IX") == (string)section.Attribute("IX"));
                // Work on a merged copy, never modify the original package while rendering.
                var geometry = new XElement(section);
                if (inherited != null && inherited != section)
                {
                    foreach (var cell in inherited.Elements(V + "Cell")) if (!geometry.Elements(V + "Cell").Any(c => (string)c.Attribute("N") == (string)cell.Attribute("N"))) geometry.Add(new XElement(cell));
                    foreach (var row in inherited.Elements(V + "Row"))
                    {
                        var own = geometry.Elements(V + "Row").FirstOrDefault(r => (string)r.Attribute("IX") == (string)row.Attribute("IX"));
                        if (own == null) geometry.Add(new XElement(row));
                        else
                        {
                            if (own.Attribute("T") == null) own.SetAttributeValue("T", (string)row.Attribute("T"));
                            foreach (var cell in row.Elements(V + "Cell")) if (DiagramDocument.Cell(own, (string)cell.Attribute("N")) == null)
                            { var old = own.Elements(V + "Cell").FirstOrDefault(c => (string)c.Attribute("N") == (string)cell.Attribute("N")); if (old != null) old.Remove(); own.Add(new XElement(cell)); }
                        }
                    }
                }
                if (DiagramDocument.Cell(geometry, "NoShow") == "1") continue;
                bool fromTemplate = section == inherited;
                double sx = fromTemplate ? w / Math.Max(.001, Num(template, null, "Width", w)) : 1;
                double sy = fromTemplate ? h / Math.Max(.001, Num(template, null, "Height", h)) : 1;
                var data = Geometry(geometry, w, h, sx, sy);
                var path = new PathShape { Data = data, StrokeThickness = Math.Max(.001, Num(shape, template, "LineWeight", .01)),
                    Fill = DiagramDocument.Cell(geometry, "NoFill") == "1" || Value(shape, template, "FillPattern", "FillStyle") == "0" ? null : BrushValue(Value(shape, template, "FillForegnd", "FillStyle"), "#FFFFFF"),
                    Stroke = DiagramDocument.Cell(geometry, "NoLine") == "1" || Value(shape, template, "LinePattern", "LineStyle") == "0" ? null : BrushValue(Value(shape, template, "LineColor", "LineStyle"), "#334155"),
                    StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
                if (Num(shape, template, "LinePattern", 1) > 1) path.StrokeDashArray = new DoubleCollection { 4, 3 };
                path.Opacity = 1 - Math.Max(0, Math.Min(1, Num(shape, template, "FillForegndTrans", 0)));
                canvas.Children.Add(path);
                AddArrows(canvas, data, shape, template, path.Stroke, path.StrokeThickness);
            }
            var children = shape.Element(V + "Shapes");
            bool inheritedChildren = children == null && template != null;
            if (inheritedChildren) children = template.Element(V + "Shapes");
            if (children != null)
            {
                Canvas group = canvas;
                if (inheritedChildren)
                {
                    group = new Canvas { RenderTransform = new ScaleTransform(w / Math.Max(.001, Num(template, null, "Width", w)), h / Math.Max(.001, Num(template, null, "Height", h))) };
                    canvas.Children.Add(group);
                }
                foreach (var child in children.Elements(V + "Shape"))
                {
                    var childView = RenderShape(child, template, depth + 1);
                    if (childView != null) group.Children.Add(childView.Visual);
                }
            }
            RenderImage(shape, template, canvas, w, h);
            var text = shape.Element(V + "Text") ?? (template == null ? null : template.Element(V + "Text"));
            view.Text = text == null ? "" : text.Value.TrimEnd('\r', '\n');
            if (view.Text.Length > 0)
            {
                var character = shape.Elements(V + "Section").FirstOrDefault(s => (string)s.Attribute("N") == "Character") ?? (template == null ? null : template.Elements(V + "Section").FirstOrDefault(s => (string)s.Attribute("N") == "Character"));
                var row = character == null ? null : character.Element(V + "Row");
                double size = Math.Max(.04, Math.Min(2, DiagramDocument.Number(DiagramDocument.Cell(row, "Size"), .125)));
                var textBlock = new TextBlock { Text = view.Text, FontSize = size, FontFamily = new FontFamily("Microsoft YaHei UI"), Foreground = BrushValue(DiagramDocument.Cell(row, "Color"), "#1E293B"), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, IsHitTestVisible = false };
                int style = (int)DiagramDocument.Number(DiagramDocument.Cell(row, "Style"), 0);
                if ((style & 1) != 0) textBlock.FontWeight = FontWeights.Bold;
                if ((style & 2) != 0) textBlock.FontStyle = FontStyles.Italic;
                var holder = new Border { Width = w, Height = h, Padding = new Thickness(.025), Child = textBlock, RenderTransform = new MatrixTransform(1, 0, 0, -1, 0, h), IsHitTestVisible = false };
                textBlock.VerticalAlignment = VerticalAlignment.Center;
                canvas.Children.Add(holder);
            }
            // A transparent local hit surface also lets users select text-only shapes.
            var hit = new Rectangle { Width = w, Height = h, Fill = Brushes.Transparent };
            canvas.Children.Add(hit);
            return view;
        }
        void RenderImage(XElement shape, XElement template, Canvas canvas, double w, double h)
        {
            var foreign = shape.Element(V + "ForeignData") ?? (template == null ? null : template.Element(V + "ForeignData"));
            if (foreign == null) return;
            string part = null;
            string owner;
            var sourcePage = document.Pages.FirstOrDefault(p => p.Xml == foreign.Document);
            if (sourcePage != null) owner = sourcePage.Part;
            else document.XmlParts.TryGetValue(foreign.Document, out owner);
            if (owner != null)
                document.Relationships(owner).TryGetValue(DiagramDocument.RelId(foreign), out part);
            byte[] bytes;
            if (part == null || !document.Parts.TryGetValue(part, out bytes)) { Warnings.Add("部分嵌入对象未显示"); return; }
            try
            {
                using (var stream = new MemoryStream(bytes))
                {
                    var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.StreamSource = stream; bitmap.DecodePixelWidth = 2048; bitmap.EndInit(); bitmap.Freeze();
                    canvas.Children.Add(new Image { Source = bitmap, Width = w, Height = h, Stretch = Stretch.Fill, RenderTransform = new MatrixTransform(1, 0, 0, -1, 0, h), IsHitTestVisible = false });
                }
            }
            catch { Warnings.Add("部分图片格式或 OLE 对象未显示"); }
        }
        PathGeometry Geometry(XElement section, double w, double h, double sx, double sy)
        {
            var result = new PathGeometry { FillRule = FillRule.Nonzero };
            PathFigure figure = null;
            Point previous = new Point();
            foreach (var row in section.Elements(V + "Row").OrderBy(r => DiagramDocument.Number((string)r.Attribute("IX"), 0)))
            {
                if ((string)row.Attribute("Del") == "1") continue;
                string type = (string)row.Attribute("T") ?? "";
                bool relative = type.StartsWith("Rel", StringComparison.Ordinal);
                Func<string, double, double> n = (name, fallback) => DiagramDocument.Number(DiagramDocument.Cell(row, name), fallback);
                double x = n("X", 0) * (relative ? w : sx), y = n("Y", 0) * (relative ? h : sy);
                var end = new Point(x, y);
                if (type == "Ellipse")
                {
                    var center = end;
                    double ax = n("A", 0) * sx - x, ay = n("B", 0) * sy - y, bx = n("C", 0) * sx - x, by = n("D", 0) * sy - y;
                    var ellipse = new EllipseGeometry(new Point(), 1, 1) { Transform = new MatrixTransform(ax, ay, bx, by, x, y) };
                    result.AddGeometry(ellipse); continue;
                }
                if (type == "MoveTo" || type == "RelMoveTo" || figure == null)
                { figure = new PathFigure { StartPoint = end, IsFilled = true }; result.Figures.Add(figure); previous = end; if (type == "MoveTo" || type == "RelMoveTo") continue; }
                if (type == "ArcTo")
                {
                    double sagitta = n("A", 0) * (sx + sy) / 2, chord = (end - previous).Length;
                    if (Math.Abs(sagitta) < .00001 || chord < .00001) figure.Segments.Add(new LineSegment(end, true));
                    else
                    { double radius = Math.Abs(chord * chord / (8 * sagitta) + sagitta / 2); figure.Segments.Add(new ArcSegment(end, new Size(radius, radius), 0, Math.Abs(sagitta) > chord / 2, sagitta > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true)); }
                }
                else if (type == "RelCubBezTo" || type == "CubicBezTo")
                    figure.Segments.Add(new BezierSegment(new Point(n("A", 0) * (relative ? w : sx), n("B", 0) * (relative ? h : sy)), new Point(n("C", 0) * (relative ? w : sx), n("D", 0) * (relative ? h : sy)), end, true));
                else if (type == "RelQuadBezTo" || type == "QuadBezTo")
                    figure.Segments.Add(new QuadraticBezierSegment(new Point(n("A", 0) * (relative ? w : sx), n("B", 0) * (relative ? h : sy)), end, true));
                else if (type == "LineTo" || type == "RelLineTo") figure.Segments.Add(new LineSegment(end, true));
                else
                {
                    Warnings.Add("部分曲线或专有几何采用近似显示");
                    if (type.EndsWith("To", StringComparison.Ordinal)) figure.Segments.Add(new LineSegment(end, true));
                }
                previous = end;
            }
            return result;
        }
        void AddArrows(Canvas canvas, PathGeometry geometry, XElement s, XElement t, Brush stroke, double weight)
        {
            if (stroke == null) return;
            var flat = geometry.GetFlattenedPathGeometry(.002, ToleranceType.Absolute);
            if (flat.Figures.Count == 0) return;
            var points = new List<Point>();
            foreach (var f in flat.Figures)
            {
                points.Add(f.StartPoint);
                foreach (var segment in f.Segments)
                { var line = segment as LineSegment; if (line != null) points.Add(line.Point); var poly = segment as PolyLineSegment; if (poly != null) points.AddRange(poly.Points); }
            }
            if (points.Count < 2) return;
            Action<Point, Point> arrow = (tip, near) =>
            {
                Vector direction = tip - near; if (direction.Length < .00001) return; direction.Normalize();
                double length = Math.Max(.08, weight * 7); Vector normal = new Vector(-direction.Y, direction.X) * length * .4;
                canvas.Children.Add(new Polygon { Fill = stroke, Points = new PointCollection { tip, tip - direction * length + normal, tip - direction * length - normal }, IsHitTestVisible = false });
            };
            if (Num(s, t, "BeginArrow", 0) > 0) arrow(points[0], points[1]);
            if (Num(s, t, "EndArrow", 0) > 0) arrow(points[points.Count - 1], points[points.Count - 2]);
        }
    }
}

