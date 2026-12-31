# YesMarkdown

A modern, offline-first Markdown preview and export plugin for **Notepad++** powered by **Edge WebView2**, **Markdig**, **KaTeX**, and **Mermaid**.

![YesMarkdown preview panel inside Notepad++ showing the export toolbar (HTML, Word, PDF, Copy), outline toggle, and rendered Markdown](YesMarkdown.png)

## Key Features

- **Preview Any File Immediately**: Supports unsaved tabs (`new 1`), extensionless files, and all file extensions out of the box (optional extension filter in Settings).
- **Offline Math Formulas (KaTeX)**: Built-in local KaTeX engine and fonts (zero CDN dependency). Supports inline `$...$`, `\(...\)`, display `$$...$$`, `\[...\]`, and fenced `math`/`latex`/`katex` blocks.
- **Offline Diagrams & Flowcharts (Mermaid)**: Built-in local Mermaid 13 engine with automatic Light/Dark mode switching. Supports flowcharts (including numbered edge/node labels), sequence diagrams, state diagrams, Gantt charts, class diagrams, and more.
- **Offline Syntax Highlighting (highlight.js)**: Built-in local `highlight.js` 11.13 with GitHub Light & Dark themes (40+ languages including Python, C/C++, C#, Java, Go, Rust, JS/TS, JSON, YAML, Bash, PowerShell, SQL, Dockerfile, Protobuf, CMake, Nginx, etc.) and language badges on code blocks.
- **Interactive Lightbox & Context Menu**: Click any image or Mermaid diagram to zoom in/out (`Esc` to close); right-click diagrams/images to **Copy Image**, **Save Image**, or **Copy Mermaid Source**. External web links open in your default browser.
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
2. Run `install-x64.cmd` (for 64-bit Notepad++), or extract `YesMarkdown-1.0.2.0-x64.zip` / `x86.zip` into `<Notepad++>\plugins\YesMarkdown\`.
3. Restart Notepad++ and click the **YesMarkdown** icon in the toolbar (or `Plugins -> YesMarkdown`).

## Building from Source

Requires Visual Studio 2022 (MSBuild + .NET Framework 4.7.2 targeting pack).

```powershell
.\build.ps1
.\makerelease.ps1
```

## Changelog

### v1.0.2 (2026-12-31)
- **Upgraded Mermaid (`11.4.1` → `13.0.0`)**: Fixes missing/dropped numbered edge and node labels (e.g., `"1. ..."`, `"2. ..."`) and dash list labels in flowcharts, while keeping pure SVG output (no `<foreignObject>`) and Light/Dark theme support.
- **Offline Syntax Highlighting (`highlight.js 11.13.0`)**: Replaces legacy ColorCode with bundled `highlight.js`, GitHub Light & Dark themes, and extra language grammars (`powershell`, `dockerfile`, `protobuf`, `cmake`, `nginx`, `dos`) covering 40+ languages. Adds language badges on code blocks while preserving clean semantic `<pre><code>` HTML on copy.
- **Context Menu & Lightbox Zoom**: Adds right-click menus for Mermaid diagrams (**Copy Image PNG**, **Save Image as PNG...**, **Zoom**, **Copy Mermaid Source**), images, and code blocks. Fixes lightbox zoom scaling (`flex-shrink: 0` + exact dimensions) and replaces single-click popups with an explicit hover **放大** button, double-click, or right-click menu.
- **External Links & Toast Feedback**: Opens `http(s)://` links in the default system browser instead of navigating the preview panel away; adds lightweight toast notifications for copy actions.
- **Improved `Ctrl+A` Selection**: Excludes the Outline sidebar and toggle button from `Ctrl+A` selection and copy output (`user-select: none` + scoped range selection).
- **Word (`.docx`) Compatibility Mode Fix**: Adds `word/settings.xml` (`compatibilityMode=15`) so Microsoft Word opens exported documents in modern native mode without the Compatibility Mode banner.
- **UI & Packaging Polish**: Enlarged **Settings** dialog fonts (`7.8pt` → `10pt`) with updated layout/branding; added clickable **GitHub Repository** and **Report Issue / Feedback** links in the **About** dialog; trimmed `lib/runtimes/` so x64 and x86 packages ship only their matching `WebView2Loader.dll`.

### v1.0.1 (2026-12-24)
- Initial public release of **YesMarkdown** with unsaved/extensionless file preview, offline KaTeX math and Mermaid diagrams, full local/inline image rendering, native `.docx` export (OMML equations & formulas-as-images mode), PDF/HTML export, UTF-8 `CF_HTML` clipboard copy, and isolated helper assemblies.

## Acknowledgements

YesMarkdown is derived from and builds upon [NppMarkdownPanel](https://github.com/mohzy83/NppMarkdownPanel) by Moritz Hasse (MIT License), with extensive enhancements including offline KaTeX math and Mermaid diagrams, full local/inline image rendering, native `.docx` Word export (OMML equations & formula-as-image mode), improved clipboard copy UX, and out-of-the-box support for unsaved/extensionless files.

## License

MIT License — see [License.txt](License.txt).
