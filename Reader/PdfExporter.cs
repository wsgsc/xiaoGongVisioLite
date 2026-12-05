using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace XiaoGong
{
    // A self-contained PDF writer. Pages use high-resolution JPEG images of the
    // same WPF renderer as the viewer, so Chinese text requires no external fonts.
    internal static class PdfExporter
    {
        static string Number(double value) { return value.ToString("0.######", CultureInfo.InvariantCulture); }
        static void Write(Stream stream, string text)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(text); stream.Write(bytes, 0, bytes.Length);
        }
        public static async Task ExportAsync(DiagramDocument document, string path, Action<int, int> progress)
        {
            var pages = document.Pages.Where(p => !p.Background).ToList();
            if (pages.Count == 0) pages = document.Pages.ToList();
            if (pages.Count == 0) throw new InvalidDataException("没有可导出的页面。");
            string full = Path.GetFullPath(path), temp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                {
                    int objects = 2 + pages.Count * 3;
                    var offsets = new List<long> { 0 };
                    Action<int, string> obj = (id, content) => { offsets.Add(output.Position); Write(output, id + " 0 obj\n" + content + "\nendobj\n"); };
                    Write(output, "%PDF-1.7\n%VisioLite\n");
                    obj(1, "<< /Type /Catalog /Pages 2 0 R >>");
                    obj(2, "<< /Type /Pages /Count " + pages.Count + " /Kids [" + String.Join(" ", Enumerable.Range(0, pages.Count).Select(i => (3 + i * 3) + " 0 R")) + "] >>");
                    for (int index = 0; index < pages.Count; index++)
                    {
                        if (progress != null) progress(index + 1, pages.Count);
                        // Let the window repaint the progress while keeping editing disabled.
                        await Dispatcher.Yield(DispatcherPriority.Background);
                        var page = pages[index];
                        var visual = new DiagramRenderer(document).Render(page);
                        double scale = Math.Min(2, Math.Min(8192 / visual.Width, 8192 / visual.Height));
                        double area = visual.Width * visual.Height * scale * scale;
                        if (area > 24000000) scale *= Math.Sqrt(24000000 / area);
                        int width = Math.Max(1, (int)Math.Ceiling(visual.Width * scale));
                        int height = Math.Max(1, (int)Math.Ceiling(visual.Height * scale));
                        visual.Measure(new Size(visual.Width, visual.Height));
                        visual.Arrange(new Rect(0, 0, visual.Width, visual.Height));
                        var drawing = new DrawingVisual();
                        using (var context = drawing.RenderOpen())
                        {
                            context.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
                            context.PushTransform(new ScaleTransform(scale, scale));
                            context.DrawRectangle(new VisualBrush(visual), null, new Rect(0, 0, visual.Width, visual.Height));
                        }
                        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32); bitmap.Render(drawing);
                        var encoder = new JpegBitmapEncoder { QualityLevel = 95 };
                        encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(bitmap, PixelFormats.Bgr24, null, 0)));
                        byte[] jpeg;
                        using (var buffer = new MemoryStream()) { encoder.Save(buffer); jpeg = buffer.ToArray(); }
                        double unit = Math.Max(1, Math.Max(page.Width, page.Height) * 72 / 14400);
                        string pdfWidth = Number(page.Width * 72 / unit), pdfHeight = Number(page.Height * 72 / unit);
                        int pageId = 3 + index * 3, contentId = pageId + 1, imageId = pageId + 2;
                        obj(pageId, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + pdfWidth + " " + pdfHeight + "] /UserUnit " + Number(unit) + " /Resources << /XObject << /PageImage " + imageId + " 0 R >> >> /Contents " + contentId + " 0 R >>");
                        string commands = "q\n" + pdfWidth + " 0 0 " + pdfHeight + " 0 0 cm\n/PageImage Do\nQ\n";
                        obj(contentId, "<< /Length " + Encoding.ASCII.GetByteCount(commands) + " >>\nstream\n" + commands + "endstream");
                        offsets.Add(output.Position);
                        Write(output, imageId + " 0 obj\n<< /Type /XObject /Subtype /Image /Width " + width + " /Height " + height + " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length " + jpeg.Length + " >>\nstream\n");
                        output.Write(jpeg, 0, jpeg.Length); Write(output, "\nendstream\nendobj\n");
                    }
                    long xref = output.Position;
                    Write(output, "xref\n0 " + (objects + 1) + "\n0000000000 65535 f \n");
                    for (int i = 1; i <= objects; i++) Write(output, offsets[i].ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
                    Write(output, "trailer\n<< /Size " + (objects + 1) + " /Root 1 0 R >>\nstartxref\n" + xref.ToString(CultureInfo.InvariantCulture) + "\n%%EOF\n");
                }
                if (File.Exists(full)) File.Replace(temp, full, null);
                else File.Move(temp, full);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
