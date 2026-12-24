using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.SyntaxHighlighting;
using MarkdigWrapper.Markdig.YamlFrontMatter;
using Ganss.Xss;

namespace MarkdigWrapper
{
    public class MarkdigMarkdownGenerator
    {
        private static readonly HtmlSanitizer htmlSanitizer = new HtmlSanitizer();
        private static readonly object renderLock = new object();

        public MarkdigMarkdownGenerator()
        {
            lock (renderLock)
            {
                htmlSanitizer.AllowedAttributes.Add("data-line");
                htmlSanitizer.AllowedAttributes.Add("class");
                htmlSanitizer.AllowedAttributes.Add("id");
                htmlSanitizer.AllowedSchemes.Add("file");
                htmlSanitizer.AllowedSchemes.Add("data");
            }
        }

        public string ConvertToHtml(string markDownText, string filepath, bool supportEscapeCharsInUris)
        {
            lock (renderLock)
            {
                return ConvertToHtmlCore(markDownText, filepath, supportEscapeCharsInUris);
            }
        }

        private string ConvertToHtmlCore(string markDownText, string filepath, bool supportEscapeCharsInUris)
        {
            var sb = new StringBuilder();
            var htmlWriter = new StringWriter(sb);
            var htmlRenderer = new HtmlRenderer(htmlWriter);

            var pipeline = new MarkdownPipelineBuilder()
                .UseAdvancedExtensions()
                // YamlFrontMatter block needs to be parsed with UseYamlFrontMatter()
                // and is then rendered as code block with UseRenderYamlFrontMatterAsCodeBlock()
                .UseYamlFrontMatter()
                .UseRenderYamlFrontMatterAsCodeBlock()
                // Syntax Highlighting
                .UseSyntaxHighlighting()
                .UsePreciseSourceLocation()
                .Build();
            try
            {
                if (!string.IsNullOrEmpty(filepath) && Path.IsPathRooted(filepath))
                {
                    htmlRenderer.BaseUrl = new Uri(filepath);
                }
                else
                {
                    htmlRenderer.BaseUrl = null;
                }
            }
            catch (Exception e)
            {
                if (e != null) { }
            }
            sb.Clear();

            var result = "";

            try
            {
                var document = Markdown.Parse(markDownText, pipeline, null);

                SetLineNoAttributeOnAllBlocks(document);

                pipeline.Setup(htmlRenderer);
                htmlRenderer.Render(document);

                htmlWriter.Flush();
                result = sb.ToString();
                result = FixFragmentLinks(result);
                result = ResolveRelativePaths(result, filepath);
            }
            catch (Exception e)
            {
                result = e.Message;
            }

            if (supportEscapeCharsInUris) result = UnescapeImageUris(result);
            if (supportEscapeCharsInUris) result = UnescapeAnchorUris(result);
            result = htmlSanitizer.Sanitize(result);
            return result;
        }

        private void SetLineNoAttributeOnAllBlocks(ContainerBlock rootBlock)
        {
            foreach (var childBlock in rootBlock)
            {
                if (childBlock is ContainerBlock)
                {
                    SetLineNoAttributeOnAllBlocks(childBlock as ContainerBlock);
                }
                var attributes = childBlock.GetAttributes();
                attributes.AddPropertyIfNotExist("data-line", childBlock.Line.ToString());
                childBlock.SetAttributes(attributes);
            }

        }

        private string UnescapeImageUris(string html)
        {
            // Unescape URI with % characters for non - US - ASCII characters in order to workaround
            // a bug under IE/Edge with local file links containing non US-ASCII chars.
            //               using System.Text.RegularExpressions;
            //string inp = " * %25%20x : `<img src=\"file:///C:/tmp/test%20nonAscii%20path/A%C4%85C%C4%87E/A%C4%84%2520(2).png\" />`";
            //outp:          * %25%20x : `<img src="file:///C:/tmp/test nonAscii path/AąCćE/AĄ%20(2).png" />`
            Regex regex = new Regex("src=\"file:///[^\"]+");
            return regex.Replace(html, m =>
            {
                return Uri.UnescapeDataString(m.Value);
            });
        }

        private string UnescapeAnchorUris(string html)
        {
            // Unescape URI with % characters for non - US - ASCII characters in order to workaround
            // a bug under IE/Edge with local file links containing non US-ASCII chars.
            //               using System.Text.RegularExpressions;
            Regex regex = new Regex("href=\"file:///[^\"]+");
            return regex.Replace(html, m =>
            {
                return Uri.UnescapeDataString(m.Value);
            });
        }

        /// <summary>
        /// Markdig resolves fragment-only links (#anchor) against BaseUrl,
        /// producing file:///path/%23anchor. Convert them back to #anchor.
        /// </summary>
        private string FixFragmentLinks(string html)
        {
            var regex = new Regex("href=\"file:///[^\"]*%23([^\"]+)\"");
            return regex.Replace(html, m =>
            {
                return "href=\"#" + m.Groups[1].Value + "\"";
            });
        }

        private string ResolveRelativePaths(string html, string baseFilePath)
        {
            string baseDir = null;
            if (!string.IsNullOrEmpty(baseFilePath))
            {
                try
                {
                    if (Path.IsPathRooted(baseFilePath))
                    {
                        baseDir = Path.GetDirectoryName(baseFilePath);
                    }
                }
                catch
                {
                    baseDir = null;
                }
            }

            var regex = new Regex(
                @"(src|href)\s*=\s*[""']((?!\s*(?:https?|ftp|file|data|about|mailto|javascript):|//)[^""']+)[""']",
                RegexOptions.IgnoreCase
            );

            return regex.Replace(html, match =>
            {
                var attribute = match.Groups[1].Value;
                var rawPath = match.Groups[2].Value.Trim();

                if (string.IsNullOrWhiteSpace(rawPath) || rawPath.StartsWith("#"))
                    return match.Value;

                try
                {
                    var decodedPath = Uri.UnescapeDataString(rawPath);

                    // Windows absolute path like C:\foo\bar.png or C:/foo/bar.png
                    if (Regex.IsMatch(decodedPath, @"^[A-Za-z]:[\\/]"))
                    {
                        var absPath = Path.GetFullPath(decodedPath);
                        return attribute + "=\"file:///" + absPath.Replace('\\', '/') + "\"";
                    }

                    // UNC path like \\server\share\img.png
                    if (decodedPath.StartsWith(@"\\"))
                    {
                        return attribute + "=\"file:" + decodedPath.Replace('\\', '/') + "\"";
                    }

                    if (string.IsNullOrEmpty(baseDir))
                        return match.Value;

                    var absolutePath = Path.GetFullPath(Path.Combine(baseDir, decodedPath));
                    return attribute + "=\"file:///" + absolutePath.Replace('\\', '/') + "\"";
                }
                catch
                {
                    return match.Value;
                }
            });
        }
    }
}
