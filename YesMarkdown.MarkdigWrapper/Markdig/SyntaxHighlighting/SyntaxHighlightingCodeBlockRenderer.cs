using System;
using System.IO;
using System.Text;
using ColorCode;
using ColorCode.Formatting;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace Markdig.SyntaxHighlighting
{
    public class SyntaxHighlightingCodeBlockRenderer : HtmlObjectRenderer<CodeBlock>
    {
        private readonly CodeBlockRenderer _underlyingRenderer;
        private readonly IStyleSheet _customCss;

        public SyntaxHighlightingCodeBlockRenderer(CodeBlockRenderer underlyingRenderer = null, IStyleSheet customCss = null)
        {
            _underlyingRenderer = underlyingRenderer ?? new CodeBlockRenderer();
            _customCss = customCss;
        }

        protected override void Write(HtmlRenderer renderer, CodeBlock obj)
        {
            var fencedCodeBlock = obj as FencedCodeBlock;
            var parser = obj.Parser as FencedCodeBlockParser;
            if (fencedCodeBlock == null || parser == null)
            {
                _underlyingRenderer.Write(renderer, obj);
                return;
            }

            var attributes = obj.TryGetAttributes() ?? new HtmlAttributes();

            var languageMoniker = fencedCodeBlock.Info.Replace(parser.InfoPrefix, string.Empty).Trim();
            // Strip optional extra parameters after space (e.g. ```mermaid title="foo")
            var spaceIdx = languageMoniker.IndexOf(' ');
            if (spaceIdx > 0) languageMoniker = languageMoniker.Substring(0, spaceIdx);

            if (string.IsNullOrEmpty(languageMoniker))
            {
                _underlyingRenderer.Write(renderer, obj);
                return;
            }

            // Case-insensitive Mermaid diagram support
            if (string.Equals(languageMoniker, "mermaid", StringComparison.OrdinalIgnoreCase))
            {
                string firstLineMermaid;
                var mermaidCode = GetCode(obj, out firstLineMermaid);
                attributes.AddClass("mermaid");
                renderer.Write("<div").WriteAttributes(attributes).Write(">");
                renderer.WriteEscape(mermaidCode);
                renderer.WriteLine("</div>");
                return;
            }

            // Fenced math/latex/katex blocks -> KaTeX display math
            if (string.Equals(languageMoniker, "math", StringComparison.OrdinalIgnoreCase)
                || string.Equals(languageMoniker, "latex", StringComparison.OrdinalIgnoreCase)
                || string.Equals(languageMoniker, "katex", StringComparison.OrdinalIgnoreCase))
            {
                string firstLineMath;
                var mathCode = GetCode(obj, out firstLineMath);
                attributes.AddClass("math");
                renderer.Write("<div").WriteAttributes(attributes).Write(">\\[");
                renderer.WriteEscape(mathCode);
                renderer.WriteLine("\\]</div>");
                return;
            }

            // Delegate all other fenced code blocks to Markdig's standard <pre><code class="language-..."> renderer
            // so bundled highlight.js (190+ languages, GitHub Light/Dark themes) handles syntax highlighting cleanly
            // and copied code retains semantic <pre><code> structure for rich editors (Zhihu, Word, Feishu, etc.).
            _underlyingRenderer.Write(renderer, obj);
        }

        private string ApplySyntaxHighlighting(ILanguage language, string code)
        {
            var codeBuilder = new StringBuilder();
            var codeWriter = new StringWriter(codeBuilder);
            var styleSheet = _customCss ?? StyleSheets.Default;
            var colourizer = new CodeColorizer();
            var htmlFormatter = new HtmlClassFormatter();
            colourizer.Colorize(code, language, htmlFormatter, styleSheet, codeWriter);
            return codeBuilder.ToString();
        }

        private static string GetCode(LeafBlock obj, out string firstLine)
        {
            var code = new StringBuilder();
            firstLine = null;
            foreach (var line in obj.Lines.Lines)
            {
                var slice = line.Slice;
                if (slice.Text == null)
                {
                    continue;
                }

                var lineText = slice.Text.Substring(slice.Start, slice.Length);

                if (firstLine == null)
                {
                    firstLine = lineText;
                }
                else
                {
                    code.AppendLine();
                }

                code.Append(lineText);
            }
            return code.ToString();
        }
    }
}
