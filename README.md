# YesMarkdown

A modern, offline-first Markdown preview and export plugin for **Notepad++** powered by **Edge WebView2**, **Markdig**, **KaTeX**, and **Mermaid**.

## Key Features

- **Preview Any File Immediately**: Supports unsaved tabs (`new 1`), extensionless files, and all file extensions out of the box (optional extension filter in Settings).
- **Offline Math Formulas (KaTeX)**: Built-in local KaTeX engine and fonts (zero CDN dependency). Supports inline `$...$`, `\(...\)`, display `$$...$$`, `\[...\]`, and fenced `math`/`latex`/`katex` blocks.
- **Offline Diagrams & Flowcharts (Mermaid)**: Built-in local Mermaid 11 engine with automatic Light/Dark mode switching. Supports flowcharts, sequence diagrams, state diagrams, Gantt charts, class diagrams, and more.
- **Full Image Support**: Renders relative paths, `../` parent paths, Windows absolute paths, spaces/Unicode filenames, Base64 `data:` URIs, and remote `http(s)://` images.
- **Rich Export Toolbar (Enabled by Default)**:
  - **Export HTML**: Standard HTML, Light Theme HTML, and **Self-Contained HTML** (embeds local images as Base64).
  - **Export Word (`.docx`)**: Pure C# OpenXML export with no external tools required:
    - Default: Native editable Word OMML equations + embedded images & Mermaid PNGs.
    - **Formulas as Images**: Exports both formulas and Mermaid diagrams as crisp 2x PNG images for maximum compatibility across web editors and document importers.
  - **Export PDF**: Direct WebView2 print-to-PDF export.
- **Seamless Copy Experience**:
  - `Ctrl+C` selection copy with proper UTF-8 `CF_HTML` + plain text (no encoding garbling on CJK Windows).
  - One-click **Copy** on every code block (writes semantic `<pre><code>` for rich editors and plain code for IDEs/terminals).
  - One-click **Copy Image** on images and Mermaid diagrams (pure Windows Bitmap + PNG binary stream).
  - One-click **LaTeX** and **Word (MathML)** copy buttons on block formulas.
- **Dark Mode, Outline & Scroll Sync**: Follows Notepad++ dark mode automatically, includes collapsible document outline, caret/viewport sync, and interactive checkboxes.

## Installation

1. Close Notepad++.
2. Run `install-x64.cmd` (for 64-bit Notepad++), or extract `YesMarkdown-1.0.0.0-x64.zip` / `x86.zip` into `<Notepad++>\plugins\YesMarkdown\`.
3. Restart Notepad++ and click the teal **YesMarkdown** icon in the toolbar (or `Plugins -> YesMarkdown`).

## Building from Source

Requires Visual Studio 2022 (MSBuild + .NET Framework 4.7.2 targeting pack).

```powershell
.\build.ps1
.\makerelease.ps1
```

## Acknowledgements

YesMarkdown is derived from and builds upon [NppMarkdownPanel](https://github.com/mohzy83/NppMarkdownPanel) by Moritz Hasse (MIT License), with extensive enhancements including offline KaTeX math and Mermaid diagrams, full local/inline image rendering, native `.docx` Word export (OMML equations & formula-as-image mode), improved clipboard copy UX, and out-of-the-box support for unsaved/extensionless files.

## License

MIT License — see [License.txt](License.txt).
