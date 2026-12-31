using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Xml.Linq;

namespace YesMarkdown.Generator
{
    /// <summary>
    /// Zero-dependency OpenXML (.docx) exporter supporting headings, paragraphs, inline formatting,
    /// code blocks, tables, lists, blockquotes, embedded PNG/JPG images (including Mermaid diagrams),
    /// and native Word OMML math equations converted from KaTeX MathML.
    /// </summary>
    public static class DocxExporter
    {
        private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace M = "http://schemas.openxmlformats.org/officeDocument/2006/math";
        private static readonly XNamespace WP = "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
        private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
        private static readonly XNamespace PIC = "http://schemas.openxmlformats.org/drawingml/2006/picture";
        private static readonly XNamespace XMLNS = "http://www.w3.org/XML/1998/namespace";

        private class ImageEntry
        {
            public string RelId;
            public string FileName;
            public byte[] PngBytes;
            public long WidthEmu;
            public long HeightEmu;
        }

        private class ExportContext
        {
            public List<ImageEntry> Images = new List<ImageEntry>();
            public int NextRelId = 2;
            public int NextDocPrId = 1;
            public Func<string, string> ResolveVirtualSrc;
        }

        public static void ExportFromXhtml(string xhtml, string outputDocxPath, Func<string, string> resolveVirtualSrc = null)
        {
            var doc = XDocument.Parse(xhtml, LoadOptions.PreserveWhitespace);
            var ctx = new ExportContext { ResolveVirtualSrc = resolveVirtualSrc };

            var body = new XElement(W + "body");
            if (doc.Root != null)
            {
                AppendBlockNodes(doc.Root.Nodes(), body, ctx, 0, false);
            }

            // Ensure Word document always ends with sectPr
            body.Add(new XElement(W + "sectPr",
                new XElement(W + "pgSz", new XAttribute(W + "w", "11906"), new XAttribute(W + "h", "16838")),
                new XElement(W + "pgMar",
                    new XAttribute(W + "top", "1440"),
                    new XAttribute(W + "right", "1440"),
                    new XAttribute(W + "bottom", "1440"),
                    new XAttribute(W + "left", "1440"),
                    new XAttribute(W + "header", "720"),
                    new XAttribute(W + "footer", "720"),
                    new XAttribute(W + "gutter", "0"))));

            var wDoc = new XDocument(
                new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(W + "document",
                    new XAttribute(XNamespace.Xmlns + "w", W),
                    new XAttribute(XNamespace.Xmlns + "r", R),
                    new XAttribute(XNamespace.Xmlns + "m", M),
                    new XAttribute(XNamespace.Xmlns + "wp", WP),
                    new XAttribute(XNamespace.Xmlns + "a", A),
                    new XAttribute(XNamespace.Xmlns + "pic", PIC),
                    body));

            var dir = Path.GetDirectoryName(outputDocxPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            if (File.Exists(outputDocxPath))
            {
                File.Delete(outputDocxPath);
            }

            using (var fs = new FileStream(outputDocxPath, FileMode.Create, FileAccess.Write))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                WriteEntry(zip, "[Content_Types].xml", BuildContentTypesXml());
                WriteEntry(zip, "_rels/.rels", BuildRootRelsXml());
                WriteEntry(zip, "word/styles.xml", BuildStylesXml());
                WriteEntry(zip, "word/settings.xml", BuildSettingsXml());
                WriteEntry(zip, "word/_rels/document.xml.rels", BuildDocumentRelsXml(ctx));
                WriteEntry(zip, "word/document.xml", wDoc.ToString(SaveOptions.DisableFormatting));

                foreach (var img in ctx.Images)
                {
                    var entry = zip.CreateEntry("word/media/" + img.FileName, CompressionLevel.NoCompression);
                    using (var es = entry.Open())
                    {
                        es.Write(img.PngBytes, 0, img.PngBytes.Length);
                    }
                }
            }
        }

        private static void WriteEntry(ZipArchive zip, string path, string content)
        {
            var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
            using (var sw = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
            {
                sw.Write(content);
            }
        }

        private static void AppendBlockNodes(IEnumerable<XNode> nodes, XElement body, ExportContext ctx, int listLevel, bool inQuote)
        {
            var pendingInline = new List<XNode>();

            Action flushInline = () =>
            {
                if (pendingInline.Count == 0) return;
                var p = BuildParagraphFromInlines(pendingInline, ctx, inQuote ? "Quote" : null);
                if (p != null) body.Add(p);
                pendingInline.Clear();
            };

            foreach (var node in nodes)
            {
                if (node is XText txt)
                {
                    if (!string.IsNullOrWhiteSpace(txt.Value))
                        pendingInline.Add(txt);
                    continue;
                }

                var el = node as XElement;
                if (el == null) continue;

                var tag = el.Name.LocalName.ToLowerInvariant();
                if (tag == "script" || tag == "style" || tag == "button" || tag == "nav")
                    continue;

                if (tag == "h1" || tag == "h2" || tag == "h3" || tag == "h4" || tag == "h5" || tag == "h6")
                {
                    flushInline();
                    var lvl = tag.Substring(1);
                    var p = BuildParagraphFromInlines(el.Nodes(), ctx, "Heading" + lvl);
                    if (p != null) body.Add(p);
                }
                else if (tag == "p")
                {
                    flushInline();
                    var p = BuildParagraphFromInlines(el.Nodes(), ctx, inQuote ? "Quote" : null);
                    if (p != null) body.Add(p);
                }
                else if (tag == "pre")
                {
                    flushInline();
                    AddCodeBlock(el.Value, body);
                }
                else if (tag == "blockquote")
                {
                    flushInline();
                    AppendBlockNodes(el.Nodes(), body, ctx, listLevel, true);
                }
                else if (tag == "ul" || tag == "ol")
                {
                    flushInline();
                    int idx = 1;
                    foreach (var li in el.Elements().Where(e => e.Name.LocalName.Equals("li", StringComparison.OrdinalIgnoreCase)))
                    {
                        var prefix = tag == "ol" ? $"{idx++}. " : "• ";
                        AddListItem(li, body, ctx, listLevel, prefix);
                    }
                }
                else if (tag == "table")
                {
                    flushInline();
                    AddTable(el, body, ctx);
                }
                else if (tag == "hr")
                {
                    flushInline();
                    body.Add(new XElement(W + "p",
                        new XElement(W + "pPr",
                            new XElement(W + "pBdr",
                                new XElement(W + "bottom",
                                    new XAttribute(W + "val", "single"),
                                    new XAttribute(W + "sz", "6"),
                                    new XAttribute(W + "space", "1"),
                                    new XAttribute(W + "color", "D0D7DE"))))));
                }
                else if (tag == "npp-math" && (string)el.Attribute("display") == "1")
                {
                    flushInline();
                    var mathEl = el.Elements().FirstOrDefault(e => e.Name.LocalName == "math");
                    if (mathEl != null)
                    {
                        var omath = ConvertMathMlToOmml(mathEl);
                        body.Add(new XElement(W + "p",
                            new XElement(W + "pPr", new XElement(W + "jc", new XAttribute(W + "val", "center"))),
                            new XElement(M + "oMathPara", omath)));
                    }
                }
                else if (tag == "div" || tag == "section" || tag == "article" || tag == "main" || tag == "body" || tag == "details")
                {
                    flushInline();
                    AppendBlockNodes(el.Nodes(), body, ctx, listLevel, inQuote);
                }
                else
                {
                    pendingInline.Add(el);
                }
            }

            flushInline();
        }

        private static void AddListItem(XElement li, XElement body, ExportContext ctx, int level, string prefix)
        {
            var inlineNodes = new List<XNode>();
            var nestedLists = new List<XElement>();

            foreach (var n in li.Nodes())
            {
                var ce = n as XElement;
                if (ce != null && (ce.Name.LocalName.Equals("ul", StringComparison.OrdinalIgnoreCase) || ce.Name.LocalName.Equals("ol", StringComparison.OrdinalIgnoreCase)))
                {
                    nestedLists.Add(ce);
                }
                else
                {
                    inlineNodes.Add(n);
                }
            }

            var p = new XElement(W + "p",
                new XElement(W + "pPr",
                    new XElement(W + "ind",
                        new XAttribute(W + "left", ((level + 1) * 360).ToString()),
                        new XAttribute(W + "hanging", "220")),
                    new XElement(W + "spacing", new XAttribute(W + "after", "80"))));

            p.Add(MakeRun(prefix, false, false, false, null));
            AppendInlineNodes(inlineNodes, p, ctx, false, false, false);
            body.Add(p);

            foreach (var nl in nestedLists)
            {
                var isOrdered = nl.Name.LocalName.Equals("ol", StringComparison.OrdinalIgnoreCase);
                int idx = 1;
                foreach (var childLi in nl.Elements().Where(e => e.Name.LocalName.Equals("li", StringComparison.OrdinalIgnoreCase)))
                {
                    var childPrefix = isOrdered ? $"{idx++}. " : "◦ ";
                    AddListItem(childLi, body, ctx, level + 1, childPrefix);
                }
            }
        }

        private static void AddCodeBlock(string code, XElement body)
        {
            var lines = (code ?? string.Empty).Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
            var p = new XElement(W + "p",
                new XElement(W + "pPr",
                    new XElement(W + "pStyle", new XAttribute(W + "val", "CodeBlock")),
                    new XElement(W + "shd", new XAttribute(W + "val", "clear"), new XAttribute(W + "color", "auto"), new XAttribute(W + "fill", "F6F8FA")),
                    new XElement(W + "pBdr",
                        new XElement(W + "top", new XAttribute(W + "val", "single"), new XAttribute(W + "sz", "4"), new XAttribute(W + "space", "4"), new XAttribute(W + "color", "E1E4E8")),
                        new XElement(W + "bottom", new XAttribute(W + "val", "single"), new XAttribute(W + "sz", "4"), new XAttribute(W + "space", "4"), new XAttribute(W + "color", "E1E4E8")),
                        new XElement(W + "left", new XAttribute(W + "val", "single"), new XAttribute(W + "sz", "4"), new XAttribute(W + "space", "6"), new XAttribute(W + "color", "E1E4E8")),
                        new XElement(W + "right", new XAttribute(W + "val", "single"), new XAttribute(W + "sz", "4"), new XAttribute(W + "space", "6"), new XAttribute(W + "color", "E1E4E8")))));

            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    p.Add(new XElement(W + "r", new XElement(W + "br")));
                }
                p.Add(MakeRun(lines[i], false, false, true, null));
            }
            body.Add(p);
        }

        private static void AddTable(XElement tableEl, XElement body, ExportContext ctx)
        {
            var tbl = new XElement(W + "tbl",
                new XElement(W + "tblPr",
                    new XElement(W + "tblW", new XAttribute(W + "w", "0"), new XAttribute(W + "type", "auto")),
                    new XElement(W + "tblBorders",
                        new XElement(W + "top", new XAttribute(W + "val", "single"), new XAttribute(W + "sz", "4"), new XAttribute(W + "space", "0"), new XAttribute(W + "color", "D0D7DE")),
                        new XElement(W + "left", new XAttribute(W + "val", "single"), new XAttribute(W + "sz", "4"), new XAttribute(W + "space", "0"), new XAttribute(W + "color", "D0D7DE")),
                        new XElement(W + "bottom", new XAttribute(W + "val", "single"), new XAttribute(W + "sz", "4"), new XAttribute(W + "space", "0"), new XAttribute(W + "color", "D0D7DE")),
                        new XElement(W + "right", new XAttribute(W + "val", "single"), new XAttribute(W + "sz", "4"), new XAttribute(W + "space", "0"), new XAttribute(W + "color", "D0D7DE")),
                        new XElement(W + "insideH", new XAttribute(W + "val", "single"), new XAttribute(W + "sz", "4"), new XAttribute(W + "space", "0"), new XAttribute(W + "color", "D0D7DE")),
                        new XElement(W + "insideV", new XAttribute(W + "val", "single"), new XAttribute(W + "sz", "4"), new XAttribute(W + "space", "0"), new XAttribute(W + "color", "D0D7DE")))));

            var rows = tableEl.Descendants().Where(e => e.Name.LocalName.Equals("tr", StringComparison.OrdinalIgnoreCase));
            foreach (var tr in rows)
            {
                var wTr = new XElement(W + "tr");
                foreach (var cell in tr.Elements().Where(e =>
                    e.Name.LocalName.Equals("th", StringComparison.OrdinalIgnoreCase) ||
                    e.Name.LocalName.Equals("td", StringComparison.OrdinalIgnoreCase)))
                {
                    bool isHeader = cell.Name.LocalName.Equals("th", StringComparison.OrdinalIgnoreCase);
                    var tcPr = new XElement(W + "tcPr",
                        new XElement(W + "tcMar",
                            new XElement(W + "top", new XAttribute(W + "w", "80"), new XAttribute(W + "type", "dxa")),
                            new XElement(W + "bottom", new XAttribute(W + "w", "80"), new XAttribute(W + "type", "dxa")),
                            new XElement(W + "left", new XAttribute(W + "w", "120"), new XAttribute(W + "type", "dxa")),
                            new XElement(W + "right", new XAttribute(W + "w", "120"), new XAttribute(W + "type", "dxa"))));
                    if (isHeader)
                    {
                        tcPr.Add(new XElement(W + "shd", new XAttribute(W + "val", "clear"), new XAttribute(W + "color", "auto"), new XAttribute(W + "fill", "F6F8FA")));
                    }
                    var wTc = new XElement(W + "tc", tcPr);
                    var p = new XElement(W + "p",
                        new XElement(W + "pPr", new XElement(W + "spacing", new XAttribute(W + "after", "40"))));
                    AppendInlineNodes(cell.Nodes(), p, ctx, isHeader, false, false);
                    wTc.Add(p);
                    wTr.Add(wTc);
                }
                tbl.Add(wTr);
            }

            body.Add(tbl);
            body.Add(new XElement(W + "p"));
        }

        private static XElement BuildParagraphFromInlines(IEnumerable<XNode> nodes, ExportContext ctx, string styleId)
        {
            var p = new XElement(W + "p");
            var pPr = new XElement(W + "pPr");
            if (!string.IsNullOrEmpty(styleId))
            {
                pPr.Add(new XElement(W + "pStyle", new XAttribute(W + "val", styleId)));
            }
            if (pPr.HasElements) p.Add(pPr);

            AppendInlineNodes(nodes, p, ctx, false, false, false);

            // Skip completely empty paragraphs
            if (p.Elements().All(e => e.Name == W + "pPr")) return null;
            return p;
        }

        private static void AppendInlineNodes(IEnumerable<XNode> nodes, XElement p, ExportContext ctx, bool bold, bool italic, bool code)
        {
            foreach (var node in nodes)
            {
                if (node is XText txt)
                {
                    var val = txt.Value;
                    if (!string.IsNullOrEmpty(val))
                    {
                        // Collapse line breaks in normal inline text
                        if (!code) val = val.Replace("\r", "").Replace("\n", " ");
                        if (val.Length > 0)
                            p.Add(MakeRun(val, bold, italic, code, null));
                    }
                    continue;
                }

                var el = node as XElement;
                if (el == null) continue;

                var tag = el.Name.LocalName.ToLowerInvariant();
                if (tag == "button" || tag == "script" || tag == "style") continue;

                if (tag == "strong" || tag == "b")
                {
                    AppendInlineNodes(el.Nodes(), p, ctx, true, italic, code);
                }
                else if (tag == "em" || tag == "i")
                {
                    AppendInlineNodes(el.Nodes(), p, ctx, bold, true, code);
                }
                else if (tag == "code")
                {
                    AppendInlineNodes(el.Nodes(), p, ctx, bold, italic, true);
                }
                else if (tag == "br")
                {
                    p.Add(new XElement(W + "r", new XElement(W + "br")));
                }
                else if (tag == "a")
                {
                    AppendInlineNodes(el.Nodes(), p, ctx, bold, italic, code);
                }
                else if (tag == "img")
                {
                    var src = (string)el.Attribute("src");
                    double scale = 1.0;
                    var scaleAttr = (string)el.Attribute("data-scale");
                    if (!string.IsNullOrEmpty(scaleAttr))
                    {
                        double.TryParse(scaleAttr, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out scale);
                        if (scale <= 0) scale = 1.0;
                    }
                    var imgEntry = LoadAndRegisterImage(src, ctx, scale);
                    if (imgEntry != null)
                    {
                        p.Add(BuildImageRun(imgEntry, ctx.NextDocPrId++));
                    }
                }
                else if (tag == "npp-math")
                {
                    var mathEl = el.Elements().FirstOrDefault(e => e.Name.LocalName == "math");
                    if (mathEl != null)
                    {
                        p.Add(ConvertMathMlToOmml(mathEl));
                    }
                }
                else
                {
                    AppendInlineNodes(el.Nodes(), p, ctx, bold, italic, code);
                }
            }
        }

        private static XElement MakeRun(string text, bool bold, bool italic, bool code, string colorHex)
        {
            var rPr = new XElement(W + "rPr");
            if (bold) rPr.Add(new XElement(W + "b"));
            if (italic) rPr.Add(new XElement(W + "i"));
            if (code)
            {
                rPr.Add(new XElement(W + "rFonts", new XAttribute(W + "ascii", "Consolas"), new XAttribute(W + "hAnsi", "Consolas"), new XAttribute(W + "cs", "Consolas")));
                rPr.Add(new XElement(W + "sz", new XAttribute(W + "val", "19")));
                rPr.Add(new XElement(W + "shd", new XAttribute(W + "val", "clear"), new XAttribute(W + "color", "auto"), new XAttribute(W + "fill", "F0F2F5")));
            }
            if (!string.IsNullOrEmpty(colorHex))
            {
                rPr.Add(new XElement(W + "color", new XAttribute(W + "val", colorHex)));
            }

            var t = new XElement(W + "t", text);
            if (text.StartsWith(" ") || text.EndsWith(" "))
            {
                t.Add(new XAttribute(XMLNS + "space", "preserve"));
            }

            return rPr.HasElements
                ? new XElement(W + "r", rPr, t)
                : new XElement(W + "r", t);
        }

        private static ImageEntry LoadAndRegisterImage(string src, ExportContext ctx, double dpiScale = 1.0)
        {
            if (string.IsNullOrEmpty(src)) return null;
            try
            {
                byte[] rawBytes = null;
                if (src.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    var comma = src.IndexOf(',');
                    if (comma > 0) rawBytes = Convert.FromBase64String(src.Substring(comma + 1));
                }
                else
                {
                    var resolved = ctx.ResolveVirtualSrc != null ? ctx.ResolveVirtualSrc(src) : src;
                    if (resolved.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
                    {
                        resolved = Uri.UnescapeDataString(resolved.Substring("file:///".Length)).Replace('/', '\\');
                    }

                    if (File.Exists(resolved))
                    {
                        rawBytes = File.ReadAllBytes(resolved);
                    }
                    else if (resolved.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                             resolved.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    {
                        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                        using (var wc = new WebClient())
                        {
                            wc.Headers.Add("User-Agent", "Mozilla/5.0");
                            rawBytes = wc.DownloadData(resolved);
                        }
                    }
                }

                if (rawBytes == null || rawBytes.Length == 0) return null;

                using (var ms = new MemoryStream(rawBytes))
                using (var img = Image.FromStream(ms))
                using (var pngMs = new MemoryStream())
                {
                    img.Save(pngMs, ImageFormat.Png);
                    var pngBytes = pngMs.ToArray();

                    // Cap width to 6.0 inches (5486400 EMU) while preserving aspect ratio
                    const long maxWidthEmu = 5486400L;
                    const long emusPerPixel = 9525L; // 96 DPI
                    long wEmu = (long)((img.Width / dpiScale) * emusPerPixel);
                    long hEmu = (long)((img.Height / dpiScale) * emusPerPixel);
                    if (wEmu > maxWidthEmu && wEmu > 0)
                    {
                        double ratio = (double)maxWidthEmu / wEmu;
                        wEmu = maxWidthEmu;
                        hEmu = (long)(hEmu * ratio);
                    }

                    var entry = new ImageEntry
                    {
                        RelId = "rId" + (++ctx.NextRelId),
                        FileName = $"image{ctx.Images.Count + 1}.png",
                        PngBytes = pngBytes,
                        WidthEmu = Math.Max(wEmu, 9525),
                        HeightEmu = Math.Max(hEmu, 9525)
                    };
                    ctx.Images.Add(entry);
                    return entry;
                }
            }
            catch
            {
                return null;
            }
        }

        private static XElement BuildImageRun(ImageEntry img, int docPrId)
        {
            return new XElement(W + "r",
                new XElement(W + "drawing",
                    new XElement(WP + "inline",
                        new XAttribute("distT", "0"),
                        new XAttribute("distB", "0"),
                        new XAttribute("distL", "0"),
                        new XAttribute("distR", "0"),
                        new XElement(WP + "extent", new XAttribute("cx", img.WidthEmu), new XAttribute("cy", img.HeightEmu)),
                        new XElement(WP + "docPr", new XAttribute("id", docPrId), new XAttribute("name", img.FileName)),
                        new XElement(WP + "cNvGraphicFramePr",
                            new XElement(A + "graphicFrameLocks", new XAttribute("noChangeAspect", "1"))),
                        new XElement(A + "graphic",
                            new XElement(A + "graphicData",
                                new XAttribute("uri", "http://schemas.openxmlformats.org/drawingml/2006/picture"),
                                new XElement(PIC + "pic",
                                    new XElement(PIC + "nvPicPr",
                                        new XElement(PIC + "cNvPr", new XAttribute("id", docPrId), new XAttribute("name", img.FileName)),
                                        new XElement(PIC + "cNvPicPr")),
                                    new XElement(PIC + "blipFill",
                                        new XElement(A + "blip", new XAttribute(R + "embed", img.RelId)),
                                        new XElement(A + "stretch", new XElement(A + "fillRect"))),
                                    new XElement(PIC + "spPr",
                                        new XElement(A + "xfrm",
                                            new XElement(A + "off", new XAttribute("x", "0"), new XAttribute("y", "0")),
                                            new XElement(A + "ext", new XAttribute("cx", img.WidthEmu), new XAttribute("cy", img.HeightEmu))),
                                        new XElement(A + "prstGeom", new XAttribute("prst", "rect"), new XElement(A + "avLst")))))))));
        }

        #region MathML to Word OMML Converter

        private static XElement ConvertMathMlToOmml(XElement mathEl)
        {
            var omath = new XElement(M + "oMath");
            foreach (var child in mathEl.Elements())
            {
                AppendOmmlNodes(child, omath);
            }
            return omath;
        }

        private static void AppendOmmlNodes(XElement el, XElement target)
        {
            var tag = el.Name.LocalName;
            switch (tag)
            {
                case "semantics":
                    var first = el.Elements().FirstOrDefault();
                    if (first != null) AppendOmmlNodes(first, target);
                    break;

                case "mrow":
                case "mstyle":
                case "mpadded":
                case "math":
                    foreach (var c in el.Elements()) AppendOmmlNodes(c, target);
                    break;

                case "mi":
                case "mn":
                case "mo":
                case "mtext":
                case "ms":
                    var txt = el.Value;
                    if (!string.IsNullOrEmpty(txt))
                    {
                        var r = new XElement(M + "r",
                            new XElement(W + "rPr",
                                new XElement(W + "rFonts", new XAttribute(W + "ascii", "Cambria Math"), new XAttribute(W + "hAnsi", "Cambria Math"))),
                            new XElement(M + "t", txt));
                        target.Add(r);
                    }
                    break;

                case "mspace":
                    target.Add(new XElement(M + "r", new XElement(M + "t", new XAttribute(XMLNS + "space", "preserve"), " ")));
                    break;

                case "mfrac":
                    var fKids = el.Elements().ToList();
                    if (fKids.Count >= 2)
                    {
                        var num = new XElement(M + "num");
                        var den = new XElement(M + "den");
                        AppendOmmlNodes(fKids[0], num);
                        AppendOmmlNodes(fKids[1], den);
                        target.Add(new XElement(M + "f", num, den));
                    }
                    break;

                case "msup":
                    var supKids = el.Elements().ToList();
                    if (supKids.Count >= 2)
                    {
                        var eEl = new XElement(M + "e");
                        var supEl = new XElement(M + "sup");
                        AppendOmmlNodes(supKids[0], eEl);
                        AppendOmmlNodes(supKids[1], supEl);
                        target.Add(new XElement(M + "sSup", eEl, supEl));
                    }
                    break;

                case "msub":
                    var subKids = el.Elements().ToList();
                    if (subKids.Count >= 2)
                    {
                        var eEl = new XElement(M + "e");
                        var subEl = new XElement(M + "sub");
                        AppendOmmlNodes(subKids[0], eEl);
                        AppendOmmlNodes(subKids[1], subEl);
                        target.Add(new XElement(M + "sSub", eEl, subEl));
                    }
                    break;

                case "msubsup":
                case "munderover":
                    var ssKids = el.Elements().ToList();
                    if (ssKids.Count >= 3)
                    {
                        var eEl = new XElement(M + "e");
                        var subEl = new XElement(M + "sub");
                        var supEl = new XElement(M + "sup");
                        AppendOmmlNodes(ssKids[0], eEl);
                        AppendOmmlNodes(ssKids[1], subEl);
                        AppendOmmlNodes(ssKids[2], supEl);
                        target.Add(new XElement(M + "sSubSup", eEl, subEl, supEl));
                    }
                    break;

                case "munder":
                    var uKids = el.Elements().ToList();
                    if (uKids.Count >= 2)
                    {
                        var eEl = new XElement(M + "e");
                        var limEl = new XElement(M + "lim");
                        AppendOmmlNodes(uKids[0], eEl);
                        AppendOmmlNodes(uKids[1], limEl);
                        target.Add(new XElement(M + "limLow", eEl, limEl));
                    }
                    break;

                case "mover":
                    var oKids = el.Elements().ToList();
                    if (oKids.Count >= 2)
                    {
                        var eEl = new XElement(M + "e");
                        var limEl = new XElement(M + "lim");
                        AppendOmmlNodes(oKids[0], eEl);
                        AppendOmmlNodes(oKids[1], limEl);
                        target.Add(new XElement(M + "limUpp", eEl, limEl));
                    }
                    break;

                case "msqrt":
                    var sqE = new XElement(M + "e");
                    foreach (var c in el.Elements()) AppendOmmlNodes(c, sqE);
                    target.Add(new XElement(M + "rad",
                        new XElement(M + "radPr", new XElement(M + "degHide", new XAttribute(M + "val", "1"))),
                        new XElement(M + "deg"),
                        sqE));
                    break;

                case "mroot":
                    var rKids = el.Elements().ToList();
                    if (rKids.Count >= 2)
                    {
                        var rE = new XElement(M + "e");
                        var rDeg = new XElement(M + "deg");
                        AppendOmmlNodes(rKids[0], rE);
                        AppendOmmlNodes(rKids[1], rDeg);
                        target.Add(new XElement(M + "rad", rDeg, rE));
                    }
                    break;

                case "mtable":
                    var mat = new XElement(M + "m");
                    foreach (var mtr in el.Elements().Where(e => e.Name.LocalName == "mtr"))
                    {
                        var mr = new XElement(M + "mr");
                        foreach (var mtd in mtr.Elements().Where(e => e.Name.LocalName == "mtd"))
                        {
                            var me = new XElement(M + "e");
                            foreach (var c in mtd.Elements()) AppendOmmlNodes(c, me);
                            mr.Add(me);
                        }
                        mat.Add(mr);
                    }
                    target.Add(mat);
                    break;

                case "annotation":
                    break;

                default:
                    foreach (var c in el.Elements()) AppendOmmlNodes(c, target);
                    break;
            }
        }

        #endregion

        #region OpenXML Boilerplate Parts

        private static string BuildContentTypesXml()
        {
            return @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Types xmlns=""http://schemas.openxmlformats.org/package/2006/content-types"">
  <Default Extension=""rels"" ContentType=""application/vnd.openxmlformats-package.relationships+xml"" />
  <Default Extension=""xml"" ContentType=""application/xml"" />
  <Default Extension=""png"" ContentType=""image/png"" />
  <Override PartName=""/word/document.xml"" ContentType=""application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"" />
  <Override PartName=""/word/styles.xml"" ContentType=""application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml"" />
  <Override PartName=""/word/settings.xml"" ContentType=""application/vnd.openxmlformats-officedocument.wordprocessingml.settings+xml"" />
</Types>";
        }

        private static string BuildRootRelsXml()
        {
            return @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"" Target=""word/document.xml"" />
</Relationships>";
        }

        private static string BuildDocumentRelsXml(ExportContext ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine(@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>");
            sb.AppendLine(@"<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">");
            sb.AppendLine(@"  <Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"" Target=""styles.xml"" />");
            sb.AppendLine(@"  <Relationship Id=""rId2"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/settings"" Target=""settings.xml"" />");
            foreach (var img in ctx.Images)
            {
                sb.AppendLine($@"  <Relationship Id=""{img.RelId}"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/image"" Target=""media/{img.FileName}"" />");
            }
            sb.AppendLine("</Relationships>");
            return sb.ToString();
        }

        private static string BuildSettingsXml()
        {
            // compatibilityMode=15 prevents Microsoft Word from opening the document in Compatibility Mode
            return @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<w:settings xmlns:w=""http://schemas.openxmlformats.org/wordprocessingml/2006/main"">
  <w:compat>
    <w:compatSetting w:name=""compatibilityMode"" w:uri=""http://schemas.microsoft.com/office/word"" w:val=""15"" />
    <w:compatSetting w:name=""overrideTableStyleFontSizeAndJustification"" w:uri=""http://schemas.microsoft.com/office/word"" w:val=""1"" />
    <w:compatSetting w:name=""enableOpenTypeFeatures"" w:uri=""http://schemas.microsoft.com/office/word"" w:val=""1"" />
    <w:compatSetting w:name=""doNotFlipMirrorIndents"" w:uri=""http://schemas.microsoft.com/office/word"" w:val=""1"" />
  </w:compat>
</w:settings>";
        }

        private static string BuildStylesXml()
        {
            return @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<w:styles xmlns:w=""http://schemas.openxmlformats.org/wordprocessingml/2006/main"">
  <w:docDefaults>
    <w:rPrDefault>
      <w:rPr>
        <w:rFonts w:ascii=""Calibri"" w:eastAsia=""Microsoft YaHei"" w:hAnsi=""Calibri"" w:cs=""Calibri"" />
        <w:sz w:val=""22"" />
        <w:szCs w:val=""22"" />
      </w:rPr>
    </w:rPrDefault>
    <w:pPrDefault>
      <w:pPr>
        <w:spacing w:after=""140"" w:line=""276"" w:lineRule=""auto"" />
      </w:pPr>
    </w:pPrDefault>
  </w:docDefaults>
  <w:style w:type=""paragraph"" w:styleId=""Heading1"">
    <w:name w:val=""heading 1"" />
    <w:pPr><w:spacing w:before=""320"" w:after=""160"" /></w:pPr>
    <w:rPr><w:b /><w:sz w:val=""40"" /><w:szCs w:val=""40"" /></w:rPr>
  </w:style>
  <w:style w:type=""paragraph"" w:styleId=""Heading2"">
    <w:name w:val=""heading 2"" />
    <w:pPr><w:spacing w:before=""260"" w:after=""120"" /></w:pPr>
    <w:rPr><w:b /><w:sz w:val=""32"" /><w:szCs w:val=""32"" /></w:rPr>
  </w:style>
  <w:style w:type=""paragraph"" w:styleId=""Heading3"">
    <w:name w:val=""heading 3"" />
    <w:pPr><w:spacing w:before=""220"" w:after=""100"" /></w:pPr>
    <w:rPr><w:b /><w:sz w:val=""28"" /><w:szCs w:val=""28"" /></w:rPr>
  </w:style>
  <w:style w:type=""paragraph"" w:styleId=""Heading4"">
    <w:name w:val=""heading 4"" />
    <w:pPr><w:spacing w:before=""180"" w:after=""80"" /></w:pPr>
    <w:rPr><w:b /><w:sz w:val=""24"" /><w:szCs w:val=""24"" /></w:rPr>
  </w:style>
  <w:style w:type=""paragraph"" w:styleId=""Heading5"">
    <w:name w:val=""heading 5"" />
    <w:pPr><w:spacing w:before=""140"" w:after=""60"" /></w:pPr>
    <w:rPr><w:b /><w:sz w:val=""22"" /><w:szCs w:val=""22"" /></w:rPr>
  </w:style>
  <w:style w:type=""paragraph"" w:styleId=""Heading6"">
    <w:name w:val=""heading 6"" />
    <w:pPr><w:spacing w:before=""120"" w:after=""60"" /></w:pPr>
    <w:rPr><w:b /><w:sz w:val=""20"" /><w:szCs w:val=""20"" /><w:color w:val=""57606A"" /></w:rPr>
  </w:style>
  <w:style w:type=""paragraph"" w:styleId=""Quote"">
    <w:name w:val=""Quote"" />
    <w:pPr>
      <w:ind w:left=""360"" />
      <w:pBdr><w:left w:val=""single"" w:sz=""18"" w:space=""8"" w:color=""D0D7DE"" /></w:pBdr>
    </w:pPr>
    <w:rPr><w:color w:val=""57606A"" /></w:rPr>
  </w:style>
  <w:style w:type=""paragraph"" w:styleId=""CodeBlock"">
    <w:name w:val=""Code Block"" />
    <w:pPr><w:spacing w:before=""100"" w:after=""140"" w:line=""240"" w:lineRule=""auto"" /></w:pPr>
    <w:rPr>
      <w:rFonts w:ascii=""Consolas"" w:hAnsi=""Consolas"" w:cs=""Consolas"" />
      <w:sz w:val=""19"" />
    </w:rPr>
  </w:style>
</w:styles>";
        }

        #endregion
    }
}
