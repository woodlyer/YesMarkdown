using YesMarkdown.Entities;
using YesMarkdown.Generator;
using YesMarkdown.Webbrowser;
using PanelCommon;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using TheArtOfDev.HtmlRenderer.WinForms.Utilities;
using Webview2Viewer;

namespace YesMarkdown.Forms
{
    public partial class MarkdownPreviewForm : DockingFormBase, IViewerInterface
    {
        const string BROWSER_HEAD_ASSETS =
            @"<link rel=""stylesheet"" href=""https://yesmarkdown-assets.invalid/katex/katex.min.css"" />
                    <link rel=""stylesheet"" href=""https://yesmarkdown-assets.invalid/highlight/HLJS_THEME_PLACEHOLDER"" />
                    <script src=""https://yesmarkdown-assets.invalid/katex/katex.min.js""></script>
                    <script src=""https://yesmarkdown-assets.invalid/katex/contrib/auto-render.min.js""></script>
                    <script src=""https://yesmarkdown-assets.invalid/mermaid/mermaid.min.js""></script>
                    <script src=""https://yesmarkdown-assets.invalid/highlight/highlight.min.js""></script>
                    <script src=""https://yesmarkdown-assets.invalid/highlight/languages/powershell.min.js""></script>
                    <script src=""https://yesmarkdown-assets.invalid/highlight/languages/dockerfile.min.js""></script>
                    <script src=""https://yesmarkdown-assets.invalid/highlight/languages/protobuf.min.js""></script>
                    <script src=""https://yesmarkdown-assets.invalid/highlight/languages/cmake.min.js""></script>
                    <script src=""https://yesmarkdown-assets.invalid/highlight/languages/nginx.min.js""></script>
                    <script src=""https://yesmarkdown-assets.invalid/highlight/languages/dos.min.js""></script>";

        const string EXPORT_HEAD_ASSETS =
            @"<link rel=""stylesheet"" href=""https://cdn.jsdelivr.net/npm/katex@0.16.11/dist/katex.min.css"" />
                    <link rel=""stylesheet"" href=""https://cdn.jsdelivr.net/gh/highlightjs/cdn-release@11.13.0/build/styles/HLJS_THEME_PLACEHOLDER"" />
                    <script src=""https://cdn.jsdelivr.net/npm/katex@0.16.11/dist/katex.min.js"" onerror=""this.remove();""></script>
                    <script src=""https://cdn.jsdelivr.net/npm/katex@0.16.11/dist/contrib/auto-render.min.js"" onerror=""this.remove();""></script>
                    <script src=""https://cdn.jsdelivr.net/npm/mermaid@13/dist/mermaid.min.js"" onerror=""this.remove();""></script>
                    <script src=""https://cdn.jsdelivr.net/gh/highlightjs/cdn-release@11.13.0/build/highlight.min.js"" onerror=""this.remove();""></script>";

        const string DEFAULT_HTML_BASE =
         @"<!DOCTYPE html>
            <html>
                <head>                    
                    <meta http-equiv=""X-UA-Compatible"" content=""IE=edge""></meta>
                    <meta http-equiv=""content-type"" content=""text/html; charset=utf-8""></meta>
                    <title>{0}</title>
                    <style type=""text/css"">
                    {1}
                    </style>
                    HEAD_ASSETS_PLACEHOLDER
                    <script>window.__nppDarkMode = DARK_MODE_PLACEHOLDER;</script>
                </head>
                <body class=""markdown-body"" style=""{2}"">
                {3}
                ENHANCEMENT_SCRIPT_PLACEHOLDER
                </body>
            </html>
            ";

        const string OUTLINE_HTML_BASE =
         @"<!DOCTYPE html>
            <html>
                <head>                    
                    <meta http-equiv=""X-UA-Compatible"" content=""IE=edge""></meta>
                    <meta http-equiv=""content-type"" content=""text/html; charset=utf-8""></meta>
                    <title>{0}</title>
                    <style type=""text/css"">
                    {1}
                    </style>
                    HEAD_ASSETS_PLACEHOLDER
                    <script>window.__nppDarkMode = DARK_MODE_PLACEHOLDER;</script>
                </head>
                <body class=""outline-enabled"" style=""{2}"">
                    <nav id=""outline-sidebar"" class=""outline-sidebar"">
                        <div class=""outline-header"">Outline</div>
                        <div id=""outline-content"" class=""outline-content""></div>
                    </nav>
                    <div id=""outline-main"" class=""outline-main markdown-body"">{3}</div>
                    <button id=""outline-toggle"" class=""outline-toggle"" title=""Toggle Outline"" onclick=""document.getElementById('outline-sidebar').classList.toggle('collapsed');this.classList.toggle('collapsed');"">&#9776;</button>
OUTLINE_SCRIPT_PLACEHOLDER
                ENHANCEMENT_SCRIPT_PLACEHOLDER
                </body>
            </html>
            ";

        const string ENHANCEMENT_SCRIPT = @"<script>
(function() {
    var mermaidIdCounter = 0;

    function getRoot() {
        return document.getElementById('outline-main') || document.body;
    }

    function extractLatex(katexEl) {
        var ann = katexEl.querySelector('annotation[encoding=""application/x-tex""]');
        return ann ? (ann.textContent || '').trim() : '';
    }

    function extractCleanMathML(katexEl) {
        var math = katexEl.querySelector('.katex-mathml math');
        if (!math) return null;
        var clone = math.cloneNode(true);
        clone.setAttribute('xmlns', 'http://www.w3.org/1998/Math/MathML');
        var sem = clone.querySelector('semantics');
        if (sem && sem.firstElementChild) {
            var expr = sem.firstElementChild;
            clone.innerHTML = '';
            clone.appendChild(expr);
        }
        return new XMLSerializer().serializeToString(clone);
    }

    function attachMathCopyButtons(root) {
        var displays = root.querySelectorAll('.katex-display');
        displays.forEach(function(disp) {
            if (disp.parentElement && disp.parentElement.classList.contains('md-math-wrap')) return;
            var wrap = document.createElement('div');
            wrap.className = 'md-math-wrap';
            disp.parentNode.insertBefore(wrap, disp);
            wrap.appendChild(disp);

            var actions = document.createElement('div');
            actions.className = 'md-math-actions';

            var btnLatex = document.createElement('button');
            btnLatex.type = 'button';
            btnLatex.className = 'md-copy-btn';
            btnLatex.textContent = 'LaTeX';
            btnLatex.title = 'Copy LaTeX source (for Zhihu / Markdown / Overleaf)';
            btnLatex.addEventListener('click', function(e) {
                e.preventDefault();
                e.stopPropagation();
                var latex = extractLatex(disp);
                if (latex) copyTextToClipboard(latex, btnLatex);
            });

            var btnWord = document.createElement('button');
            btnWord.type = 'button';
            btnWord.className = 'md-copy-btn';
            btnWord.textContent = 'Word';
            btnWord.title = 'Copy MathML (paste directly into Word as editable equation)';
            btnWord.addEventListener('click', function(e) {
                e.preventDefault();
                e.stopPropagation();
                var mathml = extractCleanMathML(disp);
                if (mathml && window.chrome && window.chrome.webview) {
                    window.chrome.webview.postMessage('copyRich;' + mathml.length + ';' + mathml + mathml);
                    flashCopied(btnWord);
                }
            });

            actions.appendChild(btnLatex);
            actions.appendChild(btnWord);
            wrap.appendChild(actions);
        });
    }

    function renderMath(root) {
        if (typeof renderMathInElement !== 'function') return;
        try {
            renderMathInElement(root, {
                delimiters: [
                    { left: '$$', right: '$$', display: true },
                    { left: '\\[', right: '\\]', display: true },
                    { left: '$', right: '$', display: false },
                    { left: '\\(', right: '\\)', display: false }
                ],
                ignoredTags: ['script', 'noscript', 'style', 'textarea', 'pre', 'code', 'option'],
                throwOnError: false
            });
            attachMathCopyButtons(root);
        } catch (e) {}
    }

    function imgToPngDataUrl(img) {
        return new Promise(function(resolve) {
            try {
                if (!img) { resolve(null); return; }
                var draw = function() {
                    try {
                        var w = img.naturalWidth || img.width || img.clientWidth;
                        var h = img.naturalHeight || img.height || img.clientHeight;
                        if (!w || !h) { resolve(null); return; }
                        var canvas = document.createElement('canvas');
                        canvas.width = w;
                        canvas.height = h;
                        var ctx = canvas.getContext('2d');
                        ctx.drawImage(img, 0, 0, w, h);
                        resolve(canvas.toDataURL('image/png'));
                    } catch (e) {
                        resolve(img.src && img.src.indexOf('data:') === 0 ? img.src : null);
                    }
                };
                if (img.complete && (img.naturalWidth > 0 || img.width > 0)) {
                    draw();
                } else {
                    img.addEventListener('load', draw, { once: true });
                    img.addEventListener('error', function() { resolve(null); }, { once: true });
                }
            } catch (e) {
                resolve(null);
            }
        });
    }

    function svgToPngDataUrl(svg) {
        return new Promise(function(resolve) {
            try {
                var rect = svg.getBoundingClientRect();
                var w = Math.ceil(rect.width || parseFloat(svg.getAttribute('width')) || 600);
                var h = Math.ceil(rect.height || parseFloat(svg.getAttribute('height')) || 400);
                var clone = svg.cloneNode(true);
                clone.setAttribute('xmlns', 'http://www.w3.org/2000/svg');
                clone.setAttribute('width', w);
                clone.setAttribute('height', h);
                var svgStr = new XMLSerializer().serializeToString(clone);
                var svgDataUrl = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svgStr);
                var img = new Image();
                img.onload = function() {
                    try {
                        var scale = 2;
                        var canvas = document.createElement('canvas');
                        canvas.width = w * scale;
                        canvas.height = h * scale;
                        var ctx = canvas.getContext('2d');
                        ctx.fillStyle = window.__nppDarkMode ? '#1e1e1e' : '#ffffff';
                        ctx.fillRect(0, 0, canvas.width, canvas.height);
                        ctx.scale(scale, scale);
                        ctx.drawImage(img, 0, 0, w, h);
                        resolve(canvas.toDataURL('image/png'));
                    } catch (e) {
                        resolve(null);
                    }
                };
                img.onerror = function() { resolve(null); };
                img.src = svgDataUrl;
            } catch (e) {
                resolve(null);
            }
        });
    }

    function showToast(msg) {
        var toast = document.getElementById('md-toast');
        if (!toast) {
            toast = document.createElement('div');
            toast.id = 'md-toast';
            toast.className = 'md-toast';
            document.body.appendChild(toast);
        }
        toast.textContent = msg;
        toast.classList.add('visible');
        clearTimeout(toast.__timer);
        toast.__timer = setTimeout(function() {
            toast.classList.remove('visible');
        }, 1600);
    }

    function flashCopied(btn) {
        if (!btn) return;
        var old = btn.textContent;
        btn.textContent = 'Copied!';
        btn.classList.add('copied');
        setTimeout(function() {
            btn.textContent = old;
            btn.classList.remove('copied');
        }, 1500);
    }

    function copyTextToClipboard(text, btn, toastMsg) {
        if (window.chrome && window.chrome.webview) {
            window.chrome.webview.postMessage('copyText;' + text);
            flashCopied(btn);
            if (toastMsg) showToast(toastMsg);
        } else if (navigator.clipboard && navigator.clipboard.writeText) {
            navigator.clipboard.writeText(text).then(function() {
                flashCopied(btn);
                if (toastMsg) showToast(toastMsg);
            }).catch(function() {});
        }
    }

    function copyImageDataUrl(dataUrl, btn, toastMsg) {
        if (!dataUrl) return;
        if (window.chrome && window.chrome.webview) {
            window.chrome.webview.postMessage('copyImage;' + dataUrl);
            flashCopied(btn);
            if (toastMsg) showToast(toastMsg);
        }
    }

    function copyImgElement(img, btn) {
        var src = img.getAttribute('src') || img.src || '';
        if (/^data:image\/svg\+xml/i.test(src)) {
            imgToPngDataUrl(img).then(function(dataUrl) {
                copyImageDataUrl(dataUrl, btn, '图片已复制');
            });
        } else if (src && window.chrome && window.chrome.webview) {
            window.chrome.webview.postMessage('copyImageSrc;' + src);
            flashCopied(btn);
            showToast('图片已复制');
        }
    }

    function saveImgElement(img) {
        var src = img.getAttribute('src') || img.src || '';
        if (!src || !(window.chrome && window.chrome.webview)) return;
        if (/^data:image\/svg\+xml/i.test(src)) {
            imgToPngDataUrl(img).then(function(dataUrl) {
                if (dataUrl) window.chrome.webview.postMessage('saveImageData;' + dataUrl);
            });
        } else if (/^data:/i.test(src)) {
            window.chrome.webview.postMessage('saveImageData;' + src);
        } else {
            window.chrome.webview.postMessage('saveImageSrc;' + src);
        }
    }

    function copyMermaidBlock(block, btn) {
        var svg = block.querySelector('svg');
        if (!svg) return;
        svgToPngDataUrl(svg).then(function(dataUrl) {
            copyImageDataUrl(dataUrl, btn, '流程图已复制为高清 PNG');
        });
    }

    function saveMermaidBlock(block) {
        var svg = block.querySelector('svg');
        if (!svg || !(window.chrome && window.chrome.webview)) return;
        svgToPngDataUrl(svg).then(function(dataUrl) {
            if (dataUrl) window.chrome.webview.postMessage('saveImageData;' + dataUrl);
        });
    }

    function attachMediaCopyButtons(root) {
        // Attach hover Zoom + Copy buttons on regular <img> elements
        var imgs = root.querySelectorAll('img');
        imgs.forEach(function(img) {
            if (img.closest('#md-lightbox')) return;
            if (img.parentElement && img.parentElement.classList.contains('md-media-wrap')) return;
            var wrap = document.createElement('span');
            wrap.className = 'md-media-wrap';
            img.parentNode.insertBefore(wrap, img);
            wrap.appendChild(img);

            var actions = document.createElement('span');
            actions.className = 'md-media-actions';

            var zoomBtn = document.createElement('button');
            zoomBtn.type = 'button';
            zoomBtn.className = 'md-copy-btn';
            zoomBtn.textContent = '放大';
            zoomBtn.title = 'Zoom image (also double-click or right-click)';
            zoomBtn.addEventListener('click', function(e) {
                e.preventDefault();
                e.stopPropagation();
                openLightboxForImg(img);
            });

            var btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'md-copy-btn';
            btn.textContent = 'Copy Image';
            btn.title = 'Copy image to clipboard';
            btn.addEventListener('click', function(e) {
                e.preventDefault();
                e.stopPropagation();
                copyImgElement(img, btn);
            });
            actions.appendChild(zoomBtn);
            actions.appendChild(btn);
            wrap.appendChild(actions);
        });
    }

    function attachMermaidCopyButton(block) {
        if (block.parentElement && block.parentElement.classList.contains('md-mermaid-wrap')) return;
        var wrap = document.createElement('div');
        wrap.className = 'md-media-wrap md-mermaid-wrap';
        block.parentNode.insertBefore(wrap, block);
        wrap.appendChild(block);

        var actions = document.createElement('div');
        actions.className = 'md-media-actions';

        var zoomBtn = document.createElement('button');
        zoomBtn.type = 'button';
        zoomBtn.className = 'md-copy-btn';
        zoomBtn.textContent = '放大';
        zoomBtn.title = 'Zoom diagram (also double-click or right-click)';
        zoomBtn.addEventListener('click', function(e) {
            e.preventDefault();
            e.stopPropagation();
            openLightboxForMermaid(block);
        });

        var btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'md-copy-btn';
        btn.textContent = 'Copy Image';
        btn.title = 'Copy diagram as PNG image (right-click for more options)';
        btn.addEventListener('click', function(e) {
            e.preventDefault();
            e.stopPropagation();
            copyMermaidBlock(block, btn);
        });
        actions.appendChild(zoomBtn);
        actions.appendChild(btn);
        wrap.appendChild(actions);
    }

    function renderMermaid(root) {
        if (typeof mermaid === 'undefined') return;
        try {
            mermaid.initialize({
                startOnLoad: false,
                theme: window.__nppDarkMode ? 'dark' : 'default',
                securityLevel: 'loose',
                htmlLabels: false,
                flowchart: { htmlLabels: false }
            });
            var blocks = root.querySelectorAll('.mermaid');
            blocks.forEach(function(block) {
                if (block.getAttribute('data-processed') === 'true') return;
                var code = block.getAttribute('data-mermaid-src') || block.textContent || '';
                if (!code.trim()) return;
                block.setAttribute('data-mermaid-src', code);
                var id = 'npp-mermaid-' + (++mermaidIdCounter);
                try {
                    var res = mermaid.render(id, code);
                    if (res && typeof res.then === 'function') {
                        res.then(function(out) {
                            block.innerHTML = out.svg;
                            block.setAttribute('data-processed', 'true');
                            if (out.bindFunctions) out.bindFunctions(block);
                            attachMermaidCopyButton(block);
                        }).catch(function(err) {
                            block.innerHTML = '<div class=""mermaid-error"">Mermaid syntax error:\n' + (err && err.message ? err.message : String(err)) + '</div>';
                            block.setAttribute('data-processed', 'true');
                        });
                    }
                } catch (err) {
                    block.innerHTML = '<div class=""mermaid-error"">Mermaid syntax error:\n' + (err && err.message ? err.message : String(err)) + '</div>';
                    block.setAttribute('data-processed', 'true');
                }
            });
        } catch (e) {}
    }

    function escapeHtml(str) {
        return (str || '')
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/""/g, '&quot;');
    }

    function detectCodeLanguage(block) {
        var cls = (block.className || '') + ' ' + ((block.querySelector('code') || {}).className || '');
        var m = cls.match(/(?:^|\s)(?:lang|language)-([a-zA-Z0-9_+#-]+)/);
        return m ? m[1] : '';
    }

    function buildSemanticCodeHtml(block) {
        var text = block.innerText || block.textContent || '';
        var lang = detectCodeLanguage(block);
        var clsAttr = lang ? (' class=""language-' + escapeHtml(lang) + '""') : '';
        return '<pre><code' + clsAttr + '>' + escapeHtml(text) + '</code></pre>';
    }

    function copyCodeBlock(block, btn) {
        var text = block.innerText || block.textContent || '';
        var html = buildSemanticCodeHtml(block);
        if (window.chrome && window.chrome.webview) {
            window.chrome.webview.postMessage('copyRich;' + text.length + ';' + text + html);
            flashCopied(btn);
        } else if (navigator.clipboard && navigator.clipboard.writeText) {
            navigator.clipboard.writeText(text).then(function() { flashCopied(btn); }).catch(function() {});
        }
    }

    function highlightCodeBlocks(root) {
        if (typeof hljs === 'undefined') return;
        var codes = root.querySelectorAll('pre > code');
        codes.forEach(function(code) {
            if (code.getAttribute('data-highlighted') === 'yes') return;
            var pre = code.parentElement;
            if (pre && (pre.classList.contains('mermaid') || pre.classList.contains('math'))) return;
            try {
                hljs.highlightElement(code);
            } catch (e) {}
        });
    }

    function attachCodeCopyButtons(root) {
        var blocks = root.querySelectorAll('pre, div.editor-colors');
        blocks.forEach(function(block) {
            if (block.tagName === 'PRE' && block.closest('div.editor-colors')) return;
            if (block.classList.contains('mermaid') || block.classList.contains('math')) return;
            if (block.parentElement && block.parentElement.classList.contains('md-code-block-wrap')) return;

            var wrap = document.createElement('div');
            wrap.className = 'md-code-block-wrap';
            block.parentNode.insertBefore(wrap, block);
            wrap.appendChild(block);

            var toolbar = document.createElement('div');
            toolbar.className = 'md-code-toolbar';

            var lang = detectCodeLanguage(block);
            if (lang) {
                var badge = document.createElement('span');
                badge.className = 'md-code-lang';
                badge.textContent = lang;
                toolbar.appendChild(badge);
            }

            var btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'md-copy-btn';
            btn.textContent = 'Copy';
            btn.title = 'Copy code (plain text for editors, code block for Zhihu/Word)';
            btn.addEventListener('click', function(e) {
                e.preventDefault();
                e.stopPropagation();
                copyCodeBlock(block, btn);
            });
            toolbar.appendChild(btn);
            wrap.appendChild(toolbar);
        });
    }

    function getContextMenu() {
        var menu = document.getElementById('md-ctx-menu');
        if (!menu) {
            menu = document.createElement('div');
            menu.id = 'md-ctx-menu';
            menu.className = 'md-ctx-menu';
            document.body.appendChild(menu);
        }
        return menu;
    }

    function hideContextMenu() {
        var menu = document.getElementById('md-ctx-menu');
        if (menu) menu.classList.remove('visible');
    }

    function showContextMenu(x, y, items) {
        var menu = getContextMenu();
        menu.innerHTML = '';
        items.forEach(function(item) {
            if (item === '-') {
                var sep = document.createElement('div');
                sep.className = 'md-ctx-sep';
                menu.appendChild(sep);
                return;
            }
            var row = document.createElement('div');
            row.className = 'md-ctx-item';
            row.textContent = item.label;
            row.addEventListener('click', function(e) {
                e.preventDefault();
                e.stopPropagation();
                hideContextMenu();
                if (item.action) item.action();
            });
            menu.appendChild(row);
        });
        menu.classList.add('visible');
        var mw = menu.offsetWidth || 180;
        var mh = menu.offsetHeight || 100;
        var px = Math.min(x, Math.max(4, window.innerWidth - mw - 6));
        var py = Math.min(y, Math.max(4, window.innerHeight - mh - 6));
        menu.style.left = px + 'px';
        menu.style.top = py + 'px';
    }

    var lightboxZoom = 1.0;
    var lightboxCopyFn = null;
    var lightboxSaveFn = null;

    function getLightbox() {
        var lb = document.getElementById('md-lightbox');
        if (!lb) {
            lb = document.createElement('div');
            lb.id = 'md-lightbox';
            lb.className = 'md-lightbox';
            lb.innerHTML =
                '<div class=""md-lightbox-stage"" id=""md-lb-stage""></div>' +
                '<div class=""md-lightbox-bar"">' +
                '<button type=""button"" class=""md-lightbox-btn"" id=""md-lb-out"">- 缩小</button>' +
                '<button type=""button"" class=""md-lightbox-btn"" id=""md-lb-reset"">100%</button>' +
                '<button type=""button"" class=""md-lightbox-btn"" id=""md-lb-in"">+ 放大</button>' +
                '<button type=""button"" class=""md-lightbox-btn"" id=""md-lb-copy"">复制图片</button>' +
                '<button type=""button"" class=""md-lightbox-btn"" id=""md-lb-save"">保存图片</button>' +
                '<button type=""button"" class=""md-lightbox-btn"" id=""md-lb-close"">关闭 (Esc)</button>' +
                '</div>';
            document.body.appendChild(lb);

            var applyZoom = function() {
                var inner = lb.querySelector('#md-lb-stage > *');
                if (inner) {
                    var bw = parseFloat(inner.getAttribute('data-base-w')) || 400;
                    var bh = parseFloat(inner.getAttribute('data-base-h')) || 300;
                    var zw = Math.max(40, Math.round(bw * lightboxZoom));
                    var zh = Math.max(30, Math.round(bh * lightboxZoom));
                    inner.setAttribute('width', zw);
                    inner.setAttribute('height', zh);
                    inner.style.width = zw + 'px';
                    inner.style.height = zh + 'px';
                    inner.style.minWidth = zw + 'px';
                    inner.style.minHeight = zh + 'px';
                }
                lb.querySelector('#md-lb-reset').textContent = Math.round(lightboxZoom * 100) + '%';
            };
            lb.__applyZoom = applyZoom;

            lb.querySelector('#md-lb-in').addEventListener('click', function(e) { e.stopPropagation(); lightboxZoom = Math.min(4, lightboxZoom + 0.25); applyZoom(); });
            lb.querySelector('#md-lb-out').addEventListener('click', function(e) { e.stopPropagation(); lightboxZoom = Math.max(0.25, lightboxZoom - 0.25); applyZoom(); });
            lb.querySelector('#md-lb-reset').addEventListener('click', function(e) { e.stopPropagation(); lightboxZoom = 1.0; applyZoom(); });
            lb.querySelector('#md-lb-copy').addEventListener('click', function(e) { e.stopPropagation(); if (lightboxCopyFn) lightboxCopyFn(); });
            lb.querySelector('#md-lb-save').addEventListener('click', function(e) { e.stopPropagation(); if (lightboxSaveFn) lightboxSaveFn(); });
            lb.querySelector('#md-lb-close').addEventListener('click', function(e) { e.stopPropagation(); lb.classList.remove('visible'); });
            lb.addEventListener('click', function(e) { if (e.target === lb) lb.classList.remove('visible'); });
            lb.addEventListener('wheel', function(e) {
                if (!lb.classList.contains('visible')) return;
                e.preventDefault();
                lightboxZoom = Math.max(0.25, Math.min(4, lightboxZoom + (e.deltaY < 0 ? 0.15 : -0.15)));
                applyZoom();
            }, { passive: false });
        }
        return lb;
    }

    function openLightboxForMermaid(block) {
        var svg = block.querySelector('svg');
        if (!svg) return;
        var vb = (svg.getAttribute('viewBox') || '').trim().split(/[\s,]+/);
        var rect = svg.getBoundingClientRect();
        var bw = (vb.length === 4 && parseFloat(vb[2]) > 0) ? parseFloat(vb[2]) : Math.max(200, Math.ceil(rect.width || 400));
        var bh = (vb.length === 4 && parseFloat(vb[3]) > 0) ? parseFloat(vb[3]) : Math.max(120, Math.ceil(rect.height || 300));
        var clone = svg.cloneNode(true);
        clone.setAttribute('data-base-w', bw);
        clone.setAttribute('data-base-h', bh);
        clone.style.removeProperty('max-width');
        clone.style.removeProperty('max-height');
        var lb = getLightbox();
        var stage = lb.querySelector('#md-lb-stage');
        stage.innerHTML = '';
        stage.appendChild(clone);
        var fitW = (window.innerWidth * 0.84) / bw;
        var fitH = (window.innerHeight * 0.76) / bh;
        lightboxZoom = Math.min(2.0, Math.max(0.5, Math.min(fitW, fitH)));
        lightboxCopyFn = function() { copyMermaidBlock(block, null); };
        lightboxSaveFn = function() { saveMermaidBlock(block); };
        lb.__applyZoom();
        lb.classList.add('visible');
    }

    function openLightboxForImg(img) {
        var bw = img.naturalWidth || img.getBoundingClientRect().width || 400;
        var bh = img.naturalHeight || img.getBoundingClientRect().height || 300;
        var clone = img.cloneNode(false);
        clone.setAttribute('data-base-w', bw);
        clone.setAttribute('data-base-h', bh);
        var lb = getLightbox();
        var stage = lb.querySelector('#md-lb-stage');
        stage.innerHTML = '';
        stage.appendChild(clone);
        var fitW = (window.innerWidth * 0.84) / bw;
        var fitH = (window.innerHeight * 0.76) / bh;
        lightboxZoom = Math.min(1.5, Math.max(0.25, Math.min(fitW, fitH)));
        lightboxCopyFn = function() { copyImgElement(img, null); };
        lightboxSaveFn = function() { saveImgElement(img); };
        lb.__applyZoom();
        lb.classList.add('visible');
    }

    function installInteractiveHandlers() {
        if (window.__nppInteractiveInstalled) return;
        window.__nppInteractiveInstalled = true;

        document.addEventListener('click', function() {
            hideContextMenu();
        });

        document.addEventListener('keydown', function(e) {
            if (e.key === 'Escape') {
                hideContextMenu();
                var lb = document.getElementById('md-lightbox');
                if (lb) lb.classList.remove('visible');
            }
        });

        document.addEventListener('contextmenu', function(e) {
            var sel = window.getSelection();
            if (sel && !sel.isCollapsed && sel.toString().trim().length > 0) {
                return; // Keep browser context menu when text is selected
            }

            var mermaidBlock = e.target.closest ? e.target.closest('.mermaid') : null;
            if (mermaidBlock && mermaidBlock.querySelector('svg')) {
                e.preventDefault();
                e.stopPropagation();
                var src = mermaidBlock.getAttribute('data-mermaid-src') || '';
                var menuItems = [
                    { label: '复制图片 (PNG)', action: function() { copyMermaidBlock(mermaidBlock, null); } },
                    { label: '保存图片为 PNG...', action: function() { saveMermaidBlock(mermaidBlock); } },
                    { label: '放大查看流程图', action: function() { openLightboxForMermaid(mermaidBlock); } }
                ];
                if (src) {
                    menuItems.push('-');
                    menuItems.push({ label: '复制 Mermaid 源码', action: function() { copyTextToClipboard(src, null, 'Mermaid 源码已复制'); } });
                }
                showContextMenu(e.clientX, e.clientY, menuItems);
                return;
            }

            var imgEl = (e.target.tagName === 'IMG' && !e.target.closest('#md-lightbox')) ? e.target : null;
            if (imgEl) {
                e.preventDefault();
                e.stopPropagation();
                showContextMenu(e.clientX, e.clientY, [
                    { label: '复制图片', action: function() { copyImgElement(imgEl, null); } },
                    { label: '保存图片...', action: function() { saveImgElement(imgEl); } },
                    { label: '放大查看图片', action: function() { openLightboxForImg(imgEl); } }
                ]);
                return;
            }

            var codeWrap = e.target.closest ? e.target.closest('.md-code-block-wrap') : null;
            if (codeWrap) {
                var pre = codeWrap.querySelector('pre, div.editor-colors');
                if (pre) {
                    e.preventDefault();
                    e.stopPropagation();
                    showContextMenu(e.clientX, e.clientY, [
                        { label: '复制代码块', action: function() { copyCodeBlock(pre, null); showToast('代码块已复制'); } }
                    ]);
                }
            }
        }, true);

        // Use double-click (plus hover '放大' button and right-click menu) to open lightbox,
        // so single clicks to focus or dismiss menus never pop the image open unexpectedly.
        document.addEventListener('dblclick', function(e) {
            if (e.target.closest && (e.target.closest('.md-copy-btn') || e.target.closest('.md-ctx-menu') || e.target.closest('#md-lightbox'))) return;

            var mermaidSvg = e.target.closest ? e.target.closest('.mermaid svg') : null;
            if (mermaidSvg) {
                var mermaidBlock = mermaidSvg.closest('.mermaid');
                if (mermaidBlock) {
                    e.preventDefault();
                    openLightboxForMermaid(mermaidBlock);
                    return;
                }
            }

            if (e.target.tagName === 'IMG' && !e.target.closest('#md-lightbox')) {
                e.preventDefault();
                openLightboxForImg(e.target);
            }
        });
    }

    window.nppCopySelection = function() {
        var sel = window.getSelection();
        if (!sel || sel.rangeCount === 0 || sel.isCollapsed) return false;

        var range = sel.getRangeAt(0);
        var container = document.createElement('div');
        container.appendChild(range.cloneContents());

        // Strip injected UI chrome (outline sidebar, copy buttons, badges, overlays) from copied content
        var uiBtns = container.querySelectorAll('.outline-sidebar, .outline-toggle, .md-copy-btn, .md-media-actions, .md-code-toolbar, .md-code-lang, .md-math-actions, .md-ctx-menu, .md-toast, .md-lightbox');
        uiBtns.forEach(function(b) { b.remove(); });

        // Normalize highlighted code blocks (both legacy ColorCode and highlight.js) into clean semantic pre/code
        container.querySelectorAll('div.editor-colors').forEach(function(cb) {
            if (!cb.parentNode) return;
            var tmp = document.createElement('div');
            tmp.innerHTML = buildSemanticCodeHtml(cb);
            if (tmp.firstChild) cb.parentNode.replaceChild(tmp.firstChild, cb);
        });
        container.querySelectorAll('pre').forEach(function(preEl) {
            if (!preEl.parentNode || !preEl.querySelector('code.hljs')) return;
            var tmp = document.createElement('div');
            tmp.innerHTML = buildSemanticCodeHtml(preEl);
            if (tmp.firstChild) preEl.parentNode.replaceChild(tmp.firstChild, preEl);
        });

        // Replace KaTeX rendered DOM with clean MathML in HTML (so Word converts to native equations)
        // and clean $latex$ in plain text (no duplicate text from katex-mathml + katex-html).
        var plainContainer = container.cloneNode(true);
        plainContainer.querySelectorAll('.katex-display, .katex').forEach(function(k) {
            if (!k.parentNode) return;
            var latex = extractLatex(k);
            var isDisp = k.classList.contains('katex-display');
            if (latex) {
                var txt = document.createTextNode(isDisp ? ('$$' + latex + '$$') : ('$' + latex + '$'));
                k.parentNode.replaceChild(txt, k);
            }
        });
        container.querySelectorAll('.katex-display, .katex').forEach(function(k) {
            if (!k.parentNode) return;
            var mathml = extractCleanMathML(k);
            if (mathml) {
                var holder = document.createElement(k.classList.contains('katex-display') ? 'div' : 'span');
                holder.innerHTML = mathml;
                k.parentNode.replaceChild(holder, k);
            }
        });

        var plainText = (plainContainer.textContent || sel.toString() || '').trim();
        var imgs = Array.prototype.slice.call(container.querySelectorAll('img'));
        var svgs = Array.prototype.slice.call(container.querySelectorAll('.mermaid svg'));

        // If user selected only a single image (no text), copy as real Windows Bitmap + PNG
        if (!plainText && imgs.length === 1 && svgs.length === 0) {
            var imgSrc = imgs[0].getAttribute('src') || '';
            if (/^data:image\/svg\+xml/i.test(imgSrc)) {
                var origImg = document.querySelector('img[src=""' + imgSrc.replace(/""/g, '\\""') + '""]') || imgs[0];
                imgToPngDataUrl(origImg).then(function(dataUrl) {
                    if (dataUrl && window.chrome && window.chrome.webview) {
                        window.chrome.webview.postMessage('copyImage;' + dataUrl);
                    }
                });
            } else if (imgSrc && window.chrome && window.chrome.webview) {
                window.chrome.webview.postMessage('copyImageSrc;' + imgSrc);
            }
            return true;
        }

        // Convert local images & mermaid SVGs inside the selection to inline Base64 PNG;
        // keep online http(s):// URLs intact so web editors like Zhihu can fetch & upload them.
        var tasks = [];
        imgs.forEach(function(clonedImg) {
            var src = clonedImg.getAttribute('src') || '';
            if (/^https?:\/\//i.test(src) && src.indexOf('yesmarkdown-local.invalid') < 0) {
                return;
            }
            var liveImg = null;
            var allLive = document.querySelectorAll('img');
            for (var i = 0; i < allLive.length; i++) {
                if (allLive[i].getAttribute('src') === src) { liveImg = allLive[i]; break; }
            }
            if (liveImg) {
                tasks.push(imgToPngDataUrl(liveImg).then(function(dataUrl) {
                    if (dataUrl) clonedImg.setAttribute('src', dataUrl);
                }));
            }
        });
        svgs.forEach(function(clonedSvg) {
            tasks.push(svgToPngDataUrl(clonedSvg).then(function(dataUrl) {
                if (dataUrl && clonedSvg.parentNode) {
                    var replacement = document.createElement('img');
                    replacement.setAttribute('src', dataUrl);
                    clonedSvg.parentNode.replaceChild(replacement, clonedSvg);
                }
            }));
        });

        Promise.all(tasks).then(function() {
            var htmlFragment = container.innerHTML;
            if (window.chrome && window.chrome.webview) {
                var textOut = plainText || sel.toString() || '';
                window.chrome.webview.postMessage('copyRich;' + textOut.length + ';' + textOut + htmlFragment);
            }
        });
        return true;
    };

    window.nppSelectAllContent = function() {
        var root = getRoot();
        var sel = window.getSelection();
        if (!sel || !root) return false;
        var range = document.createRange();
        range.selectNodeContents(root);
        sel.removeAllRanges();
        sel.addRange(range);
        return true;
    };

    if (!window.__nppCopyListenerInstalled) {
        window.__nppCopyListenerInstalled = true;
        document.addEventListener('keydown', function(e) {
            if ((e.ctrlKey || e.metaKey) && !e.altKey && (e.key === 'a' || e.key === 'A')) {
                var tag = (e.target && e.target.tagName) ? e.target.tagName.toUpperCase() : '';
                if (tag === 'INPUT' || tag === 'TEXTAREA') return;
                e.preventDefault();
                e.stopPropagation();
                window.nppSelectAllContent();
                return;
            }
            if ((e.ctrlKey || e.metaKey) && !e.altKey && (e.key === 'c' || e.key === 'C')) {
                var sel = window.getSelection();
                if (sel && !sel.isCollapsed) {
                    e.preventDefault();
                    e.stopPropagation();
                    window.nppCopySelection();
                }
            }
        }, true);

        document.addEventListener('copy', function(e) {
            var sel = window.getSelection();
            if (sel && !sel.isCollapsed && window.chrome && window.chrome.webview) {
                e.preventDefault();
                window.nppCopySelection();
            }
        }, true);
    }

    function getTopLevelKatexNodes(root) {
        var result = [];
        var all = root.querySelectorAll('.katex-display, .katex');
        for (var i = 0; i < all.length; i++) {
            var el = all[i];
            if (el.classList.contains('katex') && el.closest('.katex-display')) continue;
            result.push(el);
        }
        return result;
    }

    window.nppSetFormulaCaptureMode = function(on) {
        var id = '__npp_formula_capture_style';
        var existing = document.getElementById(id);
        if (on) {
            if (!existing) {
                var st = document.createElement('style');
                st.id = id;
                st.textContent = '.md-copy-btn, .md-math-actions, .outline-toggle { display: none !important; } ' +
                    '.katex, .katex-display { color: #000000 !important; background: #ffffff !important; } ' +
                    '.katex * { color: #000000 !important; border-color: #000000 !important; }';
                document.head.appendChild(st);
            }
        } else if (existing) {
            existing.remove();
        }
    };

    window.nppGetFormulaRects = function() {
        var root = getRoot();
        var nodes = getTopLevelKatexNodes(root);
        var sx = window.scrollX || window.pageXOffset || 0;
        var sy = window.scrollY || window.pageYOffset || 0;
        var lines = [];
        for (var i = 0; i < nodes.length; i++) {
            var target = nodes[i].classList.contains('katex-display')
                ? (nodes[i].querySelector('.katex') || nodes[i])
                : nodes[i];
            var r = target.getBoundingClientRect();
            lines.push((r.left + sx).toFixed(2) + ',' + (r.top + sy).toFixed(2) + ',' + r.width.toFixed(2) + ',' + r.height.toFixed(2));
        }
        return lines.join('\n');
    };

    window.nppExportDocxSnapshot = function(formulasAsImages) {
        var root = getRoot();
        var clone = root.cloneNode(true);
        clone.querySelectorAll('.md-copy-btn, .md-media-actions, .md-code-toolbar, .md-code-lang, .md-math-actions, .md-ctx-menu, .md-toast, .md-lightbox, script, style, nav').forEach(function(n) { n.remove(); });

        clone.querySelectorAll('div.editor-colors').forEach(function(cb) {
            if (!cb.parentNode) return;
            var tmp = document.createElement('div');
            tmp.innerHTML = buildSemanticCodeHtml(cb);
            if (tmp.firstChild) cb.parentNode.replaceChild(tmp.firstChild, cb);
        });
        clone.querySelectorAll('pre').forEach(function(preEl) {
            if (!preEl.parentNode || !preEl.querySelector('code.hljs')) return;
            var tmp = document.createElement('div');
            tmp.innerHTML = buildSemanticCodeHtml(preEl);
            if (tmp.firstChild) preEl.parentNode.replaceChild(tmp.firstChild, preEl);
        });

        var katexNodes = getTopLevelKatexNodes(clone);
        var formulaPngs = (formulasAsImages && Array.isArray(window.__nppFormulaPngs)) ? window.__nppFormulaPngs : null;
        for (var ki = 0; ki < katexNodes.length; ki++) {
            var k = katexNodes[ki];
            if (!k.parentNode) continue;
            var isDisp = k.classList.contains('katex-display');
            if (formulaPngs && formulaPngs[ki]) {
                var imgEl = document.createElement('img');
                imgEl.setAttribute('src', formulaPngs[ki]);
                imgEl.setAttribute('data-scale', '2');
                if (isDisp) {
                    var pWrap = document.createElement('p');
                    pWrap.appendChild(imgEl);
                    k.parentNode.replaceChild(pWrap, k);
                } else {
                    k.parentNode.replaceChild(imgEl, k);
                }
            } else {
                var mathml = extractCleanMathML(k);
                if (mathml) {
                    var holder = document.createElement('npp-math');
                    holder.setAttribute('display', isDisp ? '1' : '0');
                    holder.innerHTML = mathml;
                    k.parentNode.replaceChild(holder, k);
                }
            }
        }
        window.__nppFormulaPngs = null;

        var tasks = [];
        var liveMermaids = root.querySelectorAll('.mermaid svg');
        var clonedMermaids = clone.querySelectorAll('.mermaid svg');
        for (var i = 0; i < clonedMermaids.length; i++) {
            (function(clonedSvg, liveSvg) {
                tasks.push(svgToPngDataUrl(liveSvg || clonedSvg).then(function(dataUrl) {
                    if (dataUrl && clonedSvg.parentNode) {
                        var imgEl = document.createElement('img');
                        imgEl.setAttribute('src', dataUrl);
                        imgEl.setAttribute('data-scale', '2');
                        clonedSvg.parentNode.replaceChild(imgEl, clonedSvg);
                    }
                }));
            })(clonedMermaids[i], liveMermaids[i]);
        }

        clone.querySelectorAll('img').forEach(function(clonedImg) {
            var src = clonedImg.getAttribute('src') || '';
            if (/^data:image\/svg\+xml/i.test(src)) {
                var liveImg = null;
                var allLive = root.querySelectorAll('img');
                for (var j = 0; j < allLive.length; j++) {
                    if (allLive[j].getAttribute('src') === src) { liveImg = allLive[j]; break; }
                }
                if (liveImg) {
                    tasks.push(imgToPngDataUrl(liveImg).then(function(dataUrl) {
                        if (dataUrl) clonedImg.setAttribute('src', dataUrl);
                    }));
                }
            }
        });

        Promise.all(tasks).then(function() {
            var xml = new XMLSerializer().serializeToString(clone);
            if (window.chrome && window.chrome.webview) {
                window.chrome.webview.postMessage('exportDocxXml;' + xml);
            }
        });
    };

    window.nppRenderEnhancements = function() {
        var root = getRoot();
        renderMath(root);
        renderMermaid(root);
        highlightCodeBlocks(root);
        attachCodeCopyButtons(root);
        attachMediaCopyButtons(root);
        installInteractiveHandlers();
    };

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', window.nppRenderEnhancements);
    } else {
        window.nppRenderEnhancements();
    }
})();
</script>";

        const string OUTLINE_SCRIPT = @"<script>
(function(){
    var content = document.getElementById('outline-content');
    var main = document.getElementById('outline-main');
    var sidebar = document.getElementById('outline-sidebar');
    var toggle = document.getElementById('outline-toggle');

    window.buildOutline = function() {
        content.innerHTML = '';
        var hs = main.querySelectorAll('h1, h2, h3, h4, h5, h6');
        if (hs.length === 0) {
            sidebar.style.display = 'none';
            toggle.style.display = 'none';
            return;
        }
        sidebar.style.display = '';
        toggle.style.display = '';
        var min = 7;
        for (var i = 0; i < hs.length; i++) {
            var lvl = parseInt(hs[i].tagName.substring(1));
            if (lvl < min) min = lvl;
        }
        for (var i = 0; i < hs.length; i++) {
            var h = hs[i];
            var lvl = parseInt(h.tagName.substring(1)) - min + 1;
            var txt = h.textContent || h.innerText || '';
            var ln = h.getAttribute('data-line') || '';
            var a = document.createElement('a');
            a.className = 'outline-item outline-l' + lvl;
            a.setAttribute('data-line', ln);
            a.textContent = txt;
            a.addEventListener('click', function(e) {
                e.preventDefault();
                var t = main.querySelector('[data-line=""' + this.getAttribute('data-line') + '""]');
                if (t) t.scrollIntoView({behavior:'smooth',block:'start'});
            });
            content.appendChild(a);
        }
    };

    window.addEventListener('scroll', function() {
        var items = content.querySelectorAll('.outline-item');
        if (items.length === 0) return;
        var hs = main.querySelectorAll('h1, h2, h3, h4, h5, h6');
        var sp = window.scrollY + 140;
        var fl = null;
        for (var i = 0; i < hs.length; i++) {
            if (hs[i].getBoundingClientRect().top + window.scrollY <= sp) fl = hs[i].getAttribute('data-line');
        }
        for (var i = 0; i < items.length; i++) items[i].classList.remove('active');
        if (fl) {
            var m = content.querySelector('[data-line=""' + fl + '""]');
            if (m) m.classList.add('active');
        }
    });

    buildOutline();
})();
</script>";

        const string MSG_NO_SUPPORTED_FILE_EXT = "<h3>The current file <u>{0}</u> has no valid Markdown file extension.</h3><div>Valid file extensions: {1}</div>";

        private static readonly Dictionary<string, string> ImageMimeTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { ".png", "image/png" },
            { ".jpg", "image/jpeg" },
            { ".jpeg", "image/jpeg" },
            { ".gif", "image/gif" },
            { ".svg", "image/svg+xml" },
            { ".webp", "image/webp" },
            { ".bmp", "image/bmp" },
            { ".ico", "image/x-icon" },
            { ".avif", "image/avif" }
        };

        private Task<RenderResult> renderTask;
        private int renderGeneration;

        private string htmlContentForExport;
        private string htmlContentForExportWithLightTheme;
        private string htmlBodyForExport;
        private string currentMarkdownText;
        private Settings settings;
        private string currentFilePath;
        private IWebbrowserControl webbrowserControl;
        private IWebbrowserControl webview1Instance;
        private IWebbrowserControl webview2Instance;
        private bool cleanupStarted;
        private Action<int> checkboxToggleHandler;
        private Action<int> radioToggleHandler;
        private string pendingDocxExportPath;

        public void SetCheckboxToggleHandler(Action<int> handler)
        {
            checkboxToggleHandler = handler;
            if (webbrowserControl != null)
            {
                webbrowserControl.CheckboxToggleAction = handler;
            }
        }

        public void SetRadioToggleHandler(Action<int> handler)
        {
            radioToggleHandler = handler;
            if (webbrowserControl != null)
            {
                webbrowserControl.RadioToggleAction = handler;
            }
        }

        public void UpdateSettings(Settings newSettings, Action<string> openLocalFileInNppAction)
        {
            this.settings = newSettings;

            var isDarkModeEnabled = newSettings.IsDarkModeEnabled;
            if (isDarkModeEnabled)
            {
                tbPreview.BackColor = Color.FromArgb(37, 37, 38);

                foreach (ToolStripItem tsItem in tbPreview.Items)
                {
                    tsItem.ForeColor = Color.White;
                }

                toolStripStatusLabel1.ForeColor = Color.White;
                footerStatusStrip.BackColor = Color.FromArgb(37, 37, 38);
            }
            else
            {
                tbPreview.BackColor = SystemColors.Control;

                foreach (ToolStripItem tsItem in tbPreview.Items)
                {
                    tsItem.ForeColor = SystemColors.ControlText;
                }

                footerStatusStrip.BackColor = SystemColors.Control;
                toolStripStatusLabel1.ForeColor = SystemColors.ControlText;
            }

            tbPreview.Visible = newSettings.ShowToolbar;
            footerStatusStrip.Visible = newSettings.ShowStatusbar;

            if (webbrowserControl != null && webbrowserControl.GetRenderingEngineName() != settings.RenderingEngine)
            {
                InitRenderingEngine(settings, openLocalFileInNppAction);
            }
        }

        private MarkdownService markdownService;
        private ActionRef<Message> wndProcCallback;

        public static IViewerInterface InitViewer(Settings settings, ActionRef<Message> wndProcCallback)
        {
            return new MarkdownPreviewForm(settings, wndProcCallback);
        }

        private MarkdownPreviewForm(Settings settings, ActionRef<Message> wndProcCallback)
        {
            InitializeComponent();

            this.wndProcCallback = wndProcCallback;
            markdownService = new MarkdownService(new MarkdigWrapper.MarkdigWrapper());
            markdownService.PreProcessorCommandFilename = settings.PreProcessorCommandFilename;
            markdownService.PreProcessorArguments = settings.PreProcessorArguments;
            markdownService.PostProcessorCommandFilename = settings.PostProcessorCommandFilename;
            markdownService.PostProcessorArguments = settings.PostProcessorArguments;
            this.settings = settings;
            panel1.Visible = true;
        }

        public void InitRenderingEngine(Settings newSettings, Action<string> openLocalFileInNppAction)
        {
            panel1.Controls.Clear();

            if (newSettings.IsRenderingEngineIE11())
            {
                if (webview1Instance == null)
                {
                    webbrowserControl = new IE11WebbrowserControl();
                    webbrowserControl.Initialize(newSettings.ZoomLevel, openLocalFileInNppAction);
                    webview1Instance = webbrowserControl;
                }
                else
                {
                    webbrowserControl = webview1Instance;
                }
            }
            else if (newSettings.IsRenderingEngineEdge())
            {
                if (webview2Instance == null)
                {
                    webbrowserControl = new Webview2WebbrowserControl();
                    webbrowserControl.Initialize(newSettings.ZoomLevel, openLocalFileInNppAction);
                    webview2Instance = webbrowserControl;
                }
                else
                {
                    webbrowserControl = webview2Instance;
                }
            }

            webbrowserControl.AddToHost(panel1);
            webbrowserControl.RenderingDoneAction = () => { HideScreenshotAndShowBrowser(); };
            webbrowserControl.StatusTextChangedAction = (status) => { toolStripStatusLabel1.Text = status; };
            webbrowserControl.CheckboxToggleAction = checkboxToggleHandler;
            webbrowserControl.RadioToggleAction = radioToggleHandler;
            webbrowserControl.CopyRichAction = CopyRichContentToClipboard;
            webbrowserControl.CopyImageBase64Action = CopyImageDataUrlToClipboard;
            webbrowserControl.CopyImageSourceAction = CopyImageSourceToClipboard;
            webbrowserControl.SaveImageAction = SaveImageToFile;
            webbrowserControl.ExportDocxXmlAction = OnDocxXmlReceived;
        }

        private void SaveImageToFile(string src, bool isDataUrl)
        {
            if (string.IsNullOrEmpty(src)) return;

            byte[] imageBytes = null;
            string defaultName = "diagram.png";
            string defaultExt = ".png";

            try
            {
                if (isDataUrl || src.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    var commaIdx = src.IndexOf(',');
                    var base64 = commaIdx >= 0 ? src.Substring(commaIdx + 1) : src;
                    imageBytes = Convert.FromBase64String(base64);
                }
                else
                {
                    if (src.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
                    {
                        src = Uri.UnescapeDataString(src.Substring("file:///".Length)).Replace('/', '\\');
                    }

                    if (File.Exists(src))
                    {
                        imageBytes = File.ReadAllBytes(src);
                        defaultName = Path.GetFileName(src);
                        var ext = Path.GetExtension(src);
                        if (!string.IsNullOrEmpty(ext)) defaultExt = ext.ToLowerInvariant();
                    }
                    else if (src.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                             src.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    {
                        var remoteUrl = src;
                        try
                        {
                            var uriName = Path.GetFileName(new Uri(remoteUrl).LocalPath);
                            if (!string.IsNullOrWhiteSpace(uriName))
                            {
                                defaultName = uriName;
                                var ext = Path.GetExtension(uriName);
                                if (!string.IsNullOrEmpty(ext)) defaultExt = ext.ToLowerInvariant();
                            }
                        }
                        catch { }

                        using (var sfd = new SaveFileDialog())
                        {
                            sfd.Filter = "PNG Image (*.png)|*.png|JPEG Image (*.jpg;*.jpeg)|*.jpg;*.jpeg|All files (*.*)|*.*";
                            if (defaultExt == ".jpg" || defaultExt == ".jpeg") sfd.FilterIndex = 2;
                            sfd.RestoreDirectory = true;
                            sfd.InitialDirectory = GetSafeInitialDirectory();
                            sfd.FileName = defaultName;
                            if (sfd.ShowDialog() == DialogResult.OK)
                            {
                                var targetPath = sfd.FileName;
                                Task.Run(() =>
                                {
                                    try
                                    {
                                        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                                        using (var wc = new WebClient())
                                        {
                                            wc.Headers.Add("User-Agent", "Mozilla/5.0");
                                            var data = wc.DownloadData(remoteUrl);
                                            File.WriteAllBytes(targetPath, data);
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        if (!this.IsDisposed)
                                        {
                                            this.BeginInvoke(new Action(() =>
                                                MessageBox.Show("Failed to save image:\r\n" + ex.Message, "Save Image Error", MessageBoxButtons.OK, MessageBoxIcon.Error)));
                                        }
                                    }
                                });
                            }
                        }
                        return;
                    }
                }

                if (imageBytes == null || imageBytes.Length == 0) return;

                using (var sfd = new SaveFileDialog())
                {
                    sfd.Filter = "PNG Image (*.png)|*.png|JPEG Image (*.jpg;*.jpeg)|*.jpg;*.jpeg|All files (*.*)|*.*";
                    if (defaultExt == ".jpg" || defaultExt == ".jpeg") sfd.FilterIndex = 2;
                    sfd.RestoreDirectory = true;
                    sfd.InitialDirectory = GetSafeInitialDirectory();
                    sfd.FileName = defaultName;
                    if (sfd.ShowDialog() == DialogResult.OK)
                    {
                        File.WriteAllBytes(sfd.FileName, imageBytes);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to save image:\r\n" + ex.Message, "Save Image Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnDocxXmlReceived(string xhtml)
        {
            var outputPath = pendingDocxExportPath;
            pendingDocxExportPath = null;
            if (string.IsNullOrEmpty(outputPath) || string.IsNullOrEmpty(xhtml)) return;

            var resolver = webbrowserControl != null
                ? new Func<string, string>(webbrowserControl.ResolveVirtualUrlToLocalPath)
                : null;

            Task.Run(() =>
            {
                try
                {
                    DocxExporter.ExportFromXhtml(xhtml, outputPath, resolver);
                    if (!this.IsDisposed)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            MessageBox.Show("Word document exported successfully:\r\n" + outputPath, "Export Word (.docx)", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }));
                    }
                }
                catch (Exception ex)
                {
                    if (!this.IsDisposed)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            MessageBox.Show("Failed to export Word document:\r\n" + ex.Message, "Export Word Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }));
                    }
                }
            });
        }

        private void CopyRichContentToClipboard(string htmlFragment, string plainText)
        {
            try
            {
                if (string.IsNullOrEmpty(htmlFragment) && string.IsNullOrEmpty(plainText)) return;
                ClipboardHelper.CopyToClipboard(htmlFragment ?? string.Empty, plainText ?? string.Empty);
            }
            catch
            {
            }
        }

        private void CopyImageSourceToClipboard(string src)
        {
            if (string.IsNullOrEmpty(src)) return;

            if (src.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                CopyImageDataUrlToClipboard(src);
                return;
            }

            if (src.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
            {
                src = Uri.UnescapeDataString(src.Substring("file:///".Length)).Replace('/', '\\');
            }

            if (File.Exists(src))
            {
                try
                {
                    var bytes = File.ReadAllBytes(src);
                    PutImageBytesOnClipboard(bytes);
                }
                catch { }
                return;
            }

            if (src.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                src.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                Task.Run(() =>
                {
                    try
                    {
                        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                        using (var wc = new WebClient())
                        {
                            wc.Headers.Add("User-Agent", "Mozilla/5.0");
                            var bytes = wc.DownloadData(src);
                            if (bytes != null && bytes.Length > 0 && !this.IsDisposed)
                            {
                                this.BeginInvoke(new Action(() => PutImageBytesOnClipboard(bytes)));
                            }
                        }
                    }
                    catch { }
                });
            }
        }

        private void CopyImageDataUrlToClipboard(string dataUrl)
        {
            try
            {
                if (string.IsNullOrEmpty(dataUrl)) return;
                var commaIdx = dataUrl.IndexOf(',');
                var base64 = commaIdx >= 0 ? dataUrl.Substring(commaIdx + 1) : dataUrl;
                var bytes = Convert.FromBase64String(base64);
                PutImageBytesOnClipboard(bytes);
            }
            catch
            {
            }
        }

        private void PutImageBytesOnClipboard(byte[] bytes)
        {
            try
            {
                if (bytes == null || bytes.Length == 0) return;
                using (var ms = new MemoryStream(bytes))
                using (var img = Image.FromStream(ms))
                {
                    var bmp = new Bitmap(img);
                    using (var pngMs = new MemoryStream())
                    {
                        bmp.Save(pngMs, System.Drawing.Imaging.ImageFormat.Png);
                        var pngBytes = pngMs.ToArray();
                        var dataObject = new DataObject();
                        dataObject.SetData(DataFormats.Bitmap, true, bmp);
                        dataObject.SetData("PNG", false, new MemoryStream(pngBytes));
                        Clipboard.SetDataObject(dataObject, true);
                    }
                }
            }
            catch
            {
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.C) && webbrowserControl != null)
            {
                webbrowserControl.CopySelection();
                return true;
            }
            if (keyData == (Keys.Control | Keys.A) && webbrowserControl != null)
            {
                webbrowserControl.SelectAllContent();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private string AssembleHtmlDocument(string template, string title, string css, string bodyStyle, string bodyHtml, bool isBrowserPreview, bool isDarkMode)
        {
            var html = string.Format(template, WebUtility.HtmlEncode(title ?? "Untitled"), css, bodyStyle, bodyHtml);
            var headAssets = (isBrowserPreview ? BROWSER_HEAD_ASSETS : EXPORT_HEAD_ASSETS)
                .Replace("HLJS_THEME_PLACEHOLDER", isDarkMode ? "github-dark.min.css" : "github.min.css");
            html = html.Replace("HEAD_ASSETS_PLACEHOLDER", headAssets);
            html = html.Replace("DARK_MODE_PLACEHOLDER", isDarkMode ? "true" : "false");
            html = html.Replace("ENHANCEMENT_SCRIPT_PLACEHOLDER", ENHANCEMENT_SCRIPT);
            if (settings.ShowOutline)
            {
                html = InjectOutlineScript(html);
            }
            return html;
        }

        private RenderResult RenderHtmlInternal(string currentText, string filepath)
        {
            var defaultBodyStyle = "";
            var markdownStyleContent = GetCssContent();
            var htmlTemplate = settings.ShowOutline ? OUTLINE_HTML_BASE : DEFAULT_HTML_BASE;
            var safeFileName = string.IsNullOrEmpty(filepath) ? "Untitled" : Path.GetFileName(filepath);

            if (!IsValidFileExtension(filepath))
            {
                var invalidExtensionMessageBody = string.Format(MSG_NO_SUPPORTED_FILE_EXT, WebUtility.HtmlEncode(safeFileName), WebUtility.HtmlEncode(settings.SupportedFileExt));
                var invalidExtensionMessage = AssembleHtmlDocument(htmlTemplate, safeFileName, markdownStyleContent, defaultBodyStyle, invalidExtensionMessageBody, true, settings.IsDarkModeEnabled);

                return new RenderResult(invalidExtensionMessage, invalidExtensionMessage, invalidExtensionMessageBody, markdownStyleContent, invalidExtensionMessage);
            }

            var resultForBrowser = markdownService.ConvertToHtml(currentText, filepath, true);
            var resultForExport = markdownService.ConvertToHtml(currentText, filepath, false);

            var markdownHtmlBrowser = AssembleHtmlDocument(htmlTemplate, safeFileName, markdownStyleContent, defaultBodyStyle, resultForBrowser, true, settings.IsDarkModeEnabled);
            var markdownHtmlFileExport = AssembleHtmlDocument(htmlTemplate, safeFileName, markdownStyleContent, defaultBodyStyle, resultForExport, false, settings.IsDarkModeEnabled);
            var markdownHtmlFileExportWithLightTheme = AssembleHtmlDocument(htmlTemplate, safeFileName, GetCssContent(true), defaultBodyStyle, resultForExport, false, false);

            return new RenderResult(markdownHtmlBrowser, markdownHtmlFileExport, resultForBrowser, markdownStyleContent, markdownHtmlFileExportWithLightTheme);
        }

        private string GetCssContent(bool forceLightTheme = false)
        {
            var cssContent = "";
            var assemblyPath = Path.GetDirectoryName(Assembly.GetAssembly(GetType()).Location);

            var defaultCss = settings.IsDarkModeEnabled && !forceLightTheme ? Settings.DefaultDarkModeCssFile : Settings.DefaultCssFile;
            var customCssFile = settings.IsDarkModeEnabled && !forceLightTheme ? settings.CssDarkModeFileName : settings.CssFileName;
            if (File.Exists(customCssFile))
            {
                cssContent = File.ReadAllText(customCssFile);
            }
            else
            {
                cssContent = File.ReadAllText(Path.Combine(assemblyPath, defaultCss));
            }

            return cssContent;
        }

        public void RenderMarkdown(string currentText, string filepath, bool preserveVerticalScrollPosition = true)
        {
            if (webbrowserControl == null) return;

            Action renderAction = () =>
            {
                int myGeneration = ++renderGeneration;
                MakeAndDisplayScreenShot();
                webbrowserControl.PrepareContentUpdate(preserveVerticalScrollPosition);

                var context = TaskScheduler.FromCurrentSynchronizationContext();
                renderTask = new Task<RenderResult>(() => RenderHtmlInternal(currentText, filepath));
                renderTask.ContinueWith((renderedText) =>
                {
                    if (!cleanupStarted && myGeneration == renderGeneration && !renderedText.IsFaulted)
                    {
                        webbrowserControl.SetContent(renderedText.Result.ResultForBrowser, renderedText.Result.ResultBody, renderedText.Result.ResultStyle, currentFilePath);
                        htmlContentForExport = renderedText.Result.ResultForExport;
                        htmlContentForExportWithLightTheme = renderedText.Result.ResultForExportWithLightTheme;
                        htmlBodyForExport = renderedText.Result.ResultBody;
                        currentMarkdownText = currentText;
                        if (!String.IsNullOrWhiteSpace(settings.HtmlFileName))
                        {
                            bool valid = Utils.ValidateFileSelection(settings.HtmlFileName, out string fullPath, out string error, "HTML Output");
                            if (valid)
                            {
                                settings.HtmlFileName = fullPath;
                                writeHtmlContentToFile(settings.HtmlFileName);
                            }
                        }
                        webbrowserControl.SetZoomLevel(settings.ZoomLevel);
                    }

                }, context);
                renderTask.Start();
            };
            webbrowserControl.AfterInitCompletedAction = renderAction;
            if (webbrowserControl.IsInitialized())
            {
                webbrowserControl.AfterInitCompletedAction = null;
                renderAction();
            }
        }

        private void MakeAndDisplayScreenShot()
        {
            if (webbrowserControl == null) return;

            Bitmap bm = webbrowserControl.MakeScreenshot();
            if (bm != null)
            {
                pictureBoxScreenshot.Image = bm;
                pictureBoxScreenshot.Visible = true;
            }
        }

        private void HideScreenshotAndShowBrowser()
        {
            if (webbrowserControl == null) return;

            if (pictureBoxScreenshot.Image != null)
            {
                pictureBoxScreenshot.Visible = false;
                pictureBoxScreenshot.Image = null;
            }
        }

        public void ScrollToElementWithLineNo(int lineNo)
        {
            if (webbrowserControl == null) return;

            webbrowserControl.ScrollToElementWithLineNo((int)lineNo);
        }

        protected override void WndProc(ref Message m)
        {
            wndProcCallback(ref m);
            base.WndProc(ref m);
        }

        private string GetSafeInitialDirectory()
        {
            try
            {
                if (!string.IsNullOrEmpty(currentFilePath) && Path.IsPathRooted(currentFilePath))
                {
                    var dir = Path.GetDirectoryName(currentFilePath);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        return dir;
                }
            }
            catch { }
            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        private string GetSafeExportBaseFileName()
        {
            try
            {
                if (!string.IsNullOrEmpty(currentFilePath))
                {
                    var name = Path.GetFileNameWithoutExtension(currentFilePath);
                    if (!string.IsNullOrWhiteSpace(name))
                        return name;
                }
            }
            catch { }
            return "document";
        }

        public void ExportToHtml()
        {
            ShowSaveAs(false, false);
        }

        private void btnSaveHtml_Click(object sender, EventArgs e)
        {
            ShowSaveAs(false, false);
        }

        private void btnSaveLightTheme_Click(object sender, EventArgs e)
        {
            ShowSaveAs(true, false);
        }

        private void btnSaveSelfContained_Click(object sender, EventArgs e)
        {
            ShowSaveAs(true, true);
        }

        private void ShowSaveAs(bool overrideLightTheme, bool embedImages)
        {
            using (SaveFileDialog saveFileDialog = new SaveFileDialog())
            {
                saveFileDialog.Filter = "HTML files (*.html, *.htm)|*.html;*.htm|All files (*.*)|*.*";
                saveFileDialog.RestoreDirectory = true;
                saveFileDialog.InitialDirectory = GetSafeInitialDirectory();
                saveFileDialog.FileName = GetSafeExportBaseFileName() + ".html";
                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    writeHtmlContentToFile(saveFileDialog.FileName, overrideLightTheme, embedImages);
                }
            }
        }

        private void writeHtmlContentToFile(string filename, bool overrideLightTheme = false, bool embedImages = false)
        {
            if (!string.IsNullOrEmpty(filename))
            {
                var content = overrideLightTheme ? htmlContentForExportWithLightTheme : htmlContentForExport;
                if (string.IsNullOrEmpty(content)) return;
                if (embedImages)
                {
                    content = EmbedLocalImagesAsBase64(content);
                }
                File.WriteAllText(filename, content, System.Text.Encoding.UTF8);
            }
        }

        private static string EmbedLocalImagesAsBase64(string html)
        {
            if (string.IsNullOrEmpty(html)) return html;

            var regex = new Regex(@"src\s*=\s*([""'])file:///([^""']+)\1", RegexOptions.IgnoreCase);
            return regex.Replace(html, m =>
            {
                var quote = m.Groups[1].Value;
                var rawPath = m.Groups[2].Value;
                try
                {
                    var localPath = Uri.UnescapeDataString(rawPath).Replace('/', '\\');
                    if (!File.Exists(localPath)) return m.Value;
                    var ext = Path.GetExtension(localPath);
                    if (string.IsNullOrEmpty(ext) || !ImageMimeTypes.TryGetValue(ext, out string mime))
                        return m.Value;

                    var bytes = File.ReadAllBytes(localPath);
                    var b64 = Convert.ToBase64String(bytes);
                    return $"src={quote}data:{mime};base64,{b64}{quote}";
                }
                catch
                {
                    return m.Value;
                }
            });
        }

        public bool IsValidFileExtension(string filename)
        {
            if (settings.AllowAllExtensions) return true;
            if (string.IsNullOrEmpty(filename)) return settings.SupportFilesWithNoExt;

            var currentExtension = "";
            try
            {
                currentExtension = Path.GetExtension(filename).ToLower();
            }
            catch
            {
                return settings.SupportFilesWithNoExt;
            }

            if (currentExtension == "" && settings.SupportFilesWithNoExt) return true;

            try
            {
                return settings.SupportedFileExt.Split(',').Any(ext => ext != null && currentExtension.Equals("." + ext.Trim().ToLower()));
            }
            catch (Exception)
            {
                return false;
            }
        }

        public void SetMarkdownFilePath(string filepath, bool isRename = false)
        {
            if (webbrowserControl == null) return;

            if (isRename)
            {
                webbrowserControl.CurrentDocumentRenamed(filepath);
            }
            else
            {
                if (currentFilePath != filepath)
                {
                    webbrowserControl.StopScrollPositionTracking();
                }
            }

            currentFilePath = filepath;
        }

        public void Cleanup()
        {
            cleanupStarted = true;
            if (renderTask != null)
            {
                renderTask.Wait();
                renderTask = null;
            }
            if (webview2Instance != null)
            {
                webview2Instance.Dispose();
                webview2Instance = null;
            }
        }

        private static string InjectOutlineScript(string html)
        {
            return html.Replace("OUTLINE_SCRIPT_PLACEHOLDER", OUTLINE_SCRIPT);
        }

        private static string HtmlToPlainText(string html)
        {
            if (string.IsNullOrEmpty(html)) return string.Empty;
            var text = Regex.Replace(html, @"<(br|BR)\s*/?>", "\r\n");
            text = Regex.Replace(text, @"</(p|div|h[1-6]|li|tr|blockquote|pre)>", "\r\n", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"<[^>]+>", string.Empty);
            text = WebUtility.HtmlDecode(text);
            text = Regex.Replace(text, @"(\r?\n){3,}", "\r\n\r\n");
            return text.Trim();
        }

        private void btnCopyToClipboard_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(htmlContentForExport)) return;
            var htmlWithEmbeddedImages = EmbedLocalImagesAsBase64(htmlContentForExport);
            var plainText = HtmlToPlainText(htmlBodyForExport);
            ClipboardHelper.CopyToClipboard(htmlWithEmbeddedImages, plainText);
        }

        private void btnCopyPlainText_Click(object sender, EventArgs e)
        {
            var plainText = HtmlToPlainText(htmlBodyForExport);
            if (!string.IsNullOrEmpty(plainText))
            {
                ClipboardHelper.CopyToClipboard(plainText);
            }
        }

        private void btnCopyHtmlSource_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(htmlContentForExport))
            {
                ClipboardHelper.CopyToClipboard(htmlContentForExport);
            }
        }

        public void ExportToDocx(bool formulasAsImages = false)
        {
            if (webbrowserControl == null) return;

            using (SaveFileDialog saveFileDialog = new SaveFileDialog())
            {
                saveFileDialog.Filter = "Word Document (*.docx)|*.docx";
                saveFileDialog.RestoreDirectory = true;
                saveFileDialog.InitialDirectory = GetSafeInitialDirectory();
                saveFileDialog.FileName = GetSafeExportBaseFileName() + ".docx";
                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    pendingDocxExportPath = saveFileDialog.FileName;
                    webbrowserControl.RequestDocxSnapshot(formulasAsImages);
                }
            }
        }

        private void btnExportToDocx_Click(object sender, EventArgs e)
        {
            ExportToDocx(false);
        }

        private void btnExportToDocxImgFormulas_Click(object sender, EventArgs e)
        {
            ExportToDocx(true);
        }

        public void ExportToPdf()
        {
            if (webbrowserControl == null) return;

            using (SaveFileDialog saveFileDialog = new SaveFileDialog())
            {
                saveFileDialog.Filter = "PDF files (*.pdf)|*.pdf";
                saveFileDialog.RestoreDirectory = true;
                saveFileDialog.InitialDirectory = GetSafeInitialDirectory();
                saveFileDialog.FileName = GetSafeExportBaseFileName() + ".pdf";
                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    webbrowserControl.ExportToPdf(saveFileDialog.FileName);
                }
            }
        }

        private void btnExportToPdf_Click(object sender, EventArgs e)
        {
            ExportToPdf();
        }
    }
}
