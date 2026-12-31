using Microsoft.Web.WebView2.Core;
using PanelCommon;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using System.Windows.Forms;

namespace Webview2Viewer
{
    public class Webview2WebbrowserControl : IWebbrowserControl, IDisposable
    {
        const string LOCAL_FILE_HOST = "https://yesmarkdown-local.invalid";
        const string LOCAL_FILE_PREFIX = "https://yesmarkdown-local.invalid/file?path=";
        const string ASSETS_HOST_NAME = "yesmarkdown-assets.invalid";
        const string CONFIG_FOLDER_NAME = "YesMarkdown";

        private static readonly Regex FileUriRegex = new Regex(
            @"(src|href)\s*=\s*([""'])file:///([^""']+)\2",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Dictionary<string, string> MimeTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { ".png", "image/png" },
            { ".jpg", "image/jpeg" },
            { ".jpeg", "image/jpeg" },
            { ".gif", "image/gif" },
            { ".svg", "image/svg+xml" },
            { ".webp", "image/webp" },
            { ".bmp", "image/bmp" },
            { ".ico", "image/x-icon" },
            { ".tif", "image/tiff" },
            { ".tiff", "image/tiff" },
            { ".avif", "image/avif" },
            { ".css", "text/css" },
            { ".js", "application/javascript" },
            { ".woff", "font/woff" },
            { ".woff2", "font/woff2" },
            { ".ttf", "font/ttf" },
            { ".pdf", "application/pdf" },
            { ".html", "text/html" },
            { ".htm", "text/html" }
        };

        private Microsoft.Web.WebView2.WinForms.WebView2 webView;
        private bool webViewInitialized = false;

        public Action<string> StatusTextChangedAction { get; set; }
        public Action RenderingDoneAction { get; set; }
        public Action AfterInitCompletedAction { get; set; }
        public Action<int> CheckboxToggleAction { get; set; }
        public Action<int> RadioToggleAction { get; set; }
        public Action<string, string> CopyRichAction { get; set; }
        public Action<string> CopyImageBase64Action { get; set; }
        public Action<string> CopyImageSourceAction { get; set; }
        public Action<string, bool> SaveImageAction { get; set; }
        public Action<string> ExportDocxXmlAction { get; set; }

        private string currentBody;
        private string currentStyle;
        private string currentDocumentPath;

        private bool currentPageHasOutline;
        private bool forceFullReload;

        private Action<string> openLocalFileInNppAction;

        private CoreWebView2Environment environment = null;

        public Webview2WebbrowserControl()
        {
            webView = null;
        }

        public void Dispose()
        {
            webView?.Dispose();
            webView = null;
        }

        private string ResolveAssetsDirectory()
        {
            try
            {
                var asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (!string.IsNullOrEmpty(asmDir))
                {
                    var direct = Path.Combine(asmDir, "assets");
                    if (Directory.Exists(direct)) return direct;

                    var parent = Directory.GetParent(asmDir);
                    if (parent != null)
                    {
                        var parentAssets = Path.Combine(parent.FullName, "assets");
                        if (Directory.Exists(parentAssets)) return parentAssets;
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public void Initialize(int zoomLevel, Action<string> openLocalFileInNppAction)
        {
            this.openLocalFileInNppAction = openLocalFileInNppAction;
            var cacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), CONFIG_FOLDER_NAME, "webview2");
            webView = new Microsoft.Web.WebView2.WinForms.WebView2();
            webView.CoreWebView2InitializationCompleted += WebView_CoreWebView2InitializationCompleted;
            var opt = new CoreWebView2EnvironmentOptions();

            var scheduler = TaskScheduler.FromCurrentSynchronizationContext();
            CoreWebView2Environment.CreateAsync(null, cacheDir, opt)
                    .ContinueWith(envTask =>
                    {
                        if (envTask.IsFaulted)
                        {
                            return;
                        }

                        environment = envTask.Result;
                        webView.EnsureCoreWebView2Async(environment)
                            .ContinueWith(ensureTask =>
                            {
                                if (ensureTask.IsFaulted)
                                {
                                    return;
                                }

                                webView.AccessibleName = "webView";
                                webView.Name = "webView";
                                webView.ZoomFactor = ConvertToZoomFactor(zoomLevel);
                                webView.Source = new Uri("about:blank", UriKind.Absolute);
                                webView.Location = new Point(1, 27);
                                webView.Size = new Size(800, 424);
                                webView.Dock = DockStyle.Fill;
                                webView.TabIndex = 0;

                                // Ensure copy/paste shortcuts and context menu work reliably
                                webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
                                webView.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled = true;

                                // Map bundled offline assets (KaTeX, Mermaid)
                                var assetsDir = ResolveAssetsDirectory();
                                if (!string.IsNullOrEmpty(assetsDir))
                                {
                                    webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                                        ASSETS_HOST_NAME,
                                        assetsDir,
                                        CoreWebView2HostResourceAccessKind.Allow);
                                }

                                // Intercept local file/image requests (supports relative, ../, absolute, spaces, Unicode)
                                webView.CoreWebView2.AddWebResourceRequestedFilter(
                                    LOCAL_FILE_HOST + "/*",
                                    CoreWebView2WebResourceContext.All);
                                webView.CoreWebView2.WebResourceRequested += CoreWebView2_WebResourceRequested;

                                webView.NavigationStarting += OnWebBrowser_NavigationStarting;
                                webView.CoreWebView2.WebMessageReceived += WebView_WebMessageReceived;
                                webView.NavigationCompleted += WebView_NavigationCompleted;
                                webView.KeyDown += (s, ke) =>
                                {
                                    if (ke.Control && !ke.Alt && ke.KeyCode == Keys.C)
                                    {
                                        ke.Handled = true;
                                        ke.SuppressKeyPress = true;
                                        CopySelection();
                                    }
                                    else if (ke.Control && !ke.Alt && ke.KeyCode == Keys.A)
                                    {
                                        ke.Handled = true;
                                        ke.SuppressKeyPress = true;
                                        SelectAllContent();
                                    }
                                };
                                webView.ZoomFactor = ConvertToZoomFactor(zoomLevel);
                            }, scheduler);
                    }, scheduler);
        }

        private void CoreWebView2_WebResourceRequested(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            try
            {
                var uri = e.Request.Uri;
                if (string.IsNullOrEmpty(uri) || !uri.StartsWith(LOCAL_FILE_PREFIX, StringComparison.OrdinalIgnoreCase))
                    return;

                var encodedPath = uri.Substring(LOCAL_FILE_PREFIX.Length);
                var fragmentIdx = encodedPath.IndexOf('#');
                if (fragmentIdx >= 0) encodedPath = encodedPath.Substring(0, fragmentIdx);

                var localPath = Uri.UnescapeDataString(encodedPath).Replace('/', '\\');
                if (!File.Exists(localPath))
                {
                    e.Response = environment.CreateWebResourceResponse(null, 404, "Not Found", "Content-Type: text/plain\r\nAccess-Control-Allow-Origin: *");
                    return;
                }

                var ext = Path.GetExtension(localPath);
                string mimeType;
                if (string.IsNullOrEmpty(ext) || !MimeTypes.TryGetValue(ext, out mimeType))
                {
                    mimeType = "application/octet-stream";
                }

                var bytes = File.ReadAllBytes(localPath);
                var stream = new MemoryStream(bytes);
                e.Response = environment.CreateWebResourceResponse(
                    stream,
                    200,
                    "OK",
                    $"Content-Type: {mimeType}\r\nAccess-Control-Allow-Origin: *\r\nCache-Control: no-cache");
            }
            catch
            {
                try
                {
                    e.Response = environment.CreateWebResourceResponse(null, 500, "Internal Server Error", "Content-Type: text/plain");
                }
                catch { }
            }
        }

        private static string RewriteLocalFileUris(string html)
        {
            if (string.IsNullOrEmpty(html)) return html;

            return FileUriRegex.Replace(html, m =>
            {
                var attr = m.Groups[1].Value;
                var quote = m.Groups[2].Value;
                var rawPath = m.Groups[3].Value;

                try
                {
                    // Decode any existing %20 / UTF-8 escapes first, then cleanly escape for query parameter
                    var decoded = Uri.UnescapeDataString(rawPath);
                    var encoded = Uri.EscapeDataString(decoded);
                    return $"{attr}={quote}{LOCAL_FILE_PREFIX}{encoded}{quote}";
                }
                catch
                {
                    return m.Value;
                }
            });
        }

        private void WebView_CoreWebView2InitializationCompleted(object sender, CoreWebView2InitializationCompletedEventArgs e)
        {
            if (e.IsSuccess)
            {
                webViewInitialized = true;
                if (AfterInitCompletedAction != null) AfterInitCompletedAction();
            }
            else
            {
                MessageBox.Show("WebView2 Initialization Error: " + e?.InitializationException?.Message, "WebView2 Initialization Error");
            }
        }

        public void AddToHost(Control host)
        {
            host.Controls.Add(webView);
        }

        private void WebView_NavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (!IsInitialized()) return;

            if (!String.IsNullOrEmpty(currentDocumentPath) && scrollYForFilename.ContainsKey(currentDocumentPath) && scrollYForFilename[currentDocumentPath] > 0)
            {
                ExecuteWebviewAction(new Action(async () =>
                {
                    await webView.ExecuteScriptAsync("window.scrollBy(0, " + scrollYForFilename[currentDocumentPath] + " )");
                    if (RenderingDoneAction != null) RenderingDoneAction();
                }));
            }

            if (e.IsSuccess)
            {
                ExecuteWebviewAction(new Action(async () =>
                {
                    string jsScript = @"
                                window.addEventListener('scrollend', function() {
                                    window.chrome.webview.postMessage('scrollEndUpdate;' + window.scrollY);
                                });
                            ";
                    await webView.ExecuteScriptAsync(jsScript);
                }));

                ExecuteWebviewAction(new Action(async () =>
                {
                    await webView.ExecuteScriptAsync(checkboxToggleScript);
                }));

                ExecuteWebviewAction(new Action(async () =>
                {
                    await webView.ExecuteScriptAsync(radioToggleScript);
                }));

                blockScrollUpdates = false;
            }
        }

        public Bitmap MakeScreenshot()
        {
            if (!IsInitialized()) return null;
            return null;
        }

        public void PrepareContentUpdate(bool preserveVerticalScrollPosition)
        {
            if (!IsInitialized()) return;
        }

        const string scrollScript =
            "var element = document.querySelector('[data-line=\"{0}\"]');\n" +
            "if (element) {{\n" +
            "  var headerOffset = 10;\n" +
            "  var elementPosition = element.getBoundingClientRect().top;\n" +
            "  var offsetPosition = elementPosition + window.pageYOffset - headerOffset;\n" +
            "  window.scrollTo({{top: offsetPosition}});\n" +
            "}}";

        const string checkboxToggleScript = @"
            var checkboxes = document.querySelectorAll('input[type=""checkbox""]');
            for (var i = 0; i < checkboxes.length; i++) {
                checkboxes[i].disabled = false;
            }
            if (!window.__checkboxToggleHandlerInstalled) {
                window.__checkboxToggleHandlerInstalled = true;
                document.addEventListener('click', function(e) {
                    if (e.target.tagName === 'INPUT' && e.target.type === 'checkbox') {
                        e.preventDefault();
                        var line = e.target.closest('[data-line]');
                        if (line) {
                            window.chrome.webview.postMessage('checkboxToggle;' + line.getAttribute('data-line'));
                        }
                    }
                }, true);
            }";

        const string radioToggleScript = @"
            var lis = document.querySelectorAll('li[data-line]');
            for (var i = 0; i < lis.length; i++) {
                var li = lis[i];
                var text = li.innerHTML;
                if (/^\([ xX]\)\s/.test(text)) {
                    li.innerHTML = text.replace(/^\([ xX]\)/, '<span class=""md-radio"">$&</span>');
                }
            }
            if (!window.__radioToggleHandlerInstalled) {
                window.__radioToggleHandlerInstalled = true;
                document.addEventListener('click', function(e) {
                    if (e.target.classList && e.target.classList.contains('md-radio')) {
                        e.preventDefault();
                        var line = e.target.closest('[data-line]');
                        if (line) {
                            var parentList = e.target.closest('ul, ol');
                            if (parentList) {
                                var radios = parentList.querySelectorAll('.md-radio');
                                for (var j = 0; j < radios.length; j++) {
                                    radios[j].textContent = '( )';
                                }
                            }
                            e.target.textContent = '(x)';
                            window.chrome.webview.postMessage('radioToggle;' + line.getAttribute('data-line'));
                        }
                    }
                }, true);
            }";

        public void ScrollToElementWithLineNo(int lineNo)
        {
            if (!IsInitialized()) return;
            if (lineNo <= 0) lineNo = 0;
            ExecuteWebviewAction(new Action(async () =>
            {
                await webView.ExecuteScriptAsync(string.Format(scrollScript, lineNo));
            }));
        }

        public void SetContent(string content, string body, string style, string currentDocumentPath)
        {
            if (!IsInitialized()) return;

            content = RewriteLocalFileUris(content);
            body = RewriteLocalFileUris(body);

            var fullReload = false;
            if (forceFullReload)
            {
                forceFullReload = false;
                fullReload = true;
            }
            if (this.currentDocumentPath != currentDocumentPath)
            {
                this.currentDocumentPath = currentDocumentPath;
                fullReload = true;
            }

            // If theme/style changed, do a full reload so Mermaid theme updates cleanly too
            if (!fullReload && currentStyle != null && currentStyle != style)
            {
                fullReload = true;
            }

            var pageHasOutline = content.Contains("<nav id=\"outline-sidebar\"");
            if (!fullReload && this.currentPageHasOutline != pageHasOutline)
            {
                fullReload = true;
            }
            this.currentPageHasOutline = pageHasOutline;

            if (!fullReload && currentBody != null && currentStyle != null)
            {
                if (currentBody != body)
                {
                    currentBody = body;
                    ExecuteWebviewAction(new Action(async () =>
                    {
                        await webView.ExecuteScriptAsync(
                            "(function(){var om=document.getElementById('outline-main');if(om){om.innerHTML='" + HttpUtility.JavaScriptStringEncode(currentBody) + "';if(window.buildOutline)window.buildOutline();}else{document.body.innerHTML='" + HttpUtility.JavaScriptStringEncode(currentBody) + "';}})();" +
                            "if(typeof window.nppRenderEnhancements==='function'){window.nppRenderEnhancements();}"
                        );
                        await webView.ExecuteScriptAsync(checkboxToggleScript);
                        await webView.ExecuteScriptAsync(radioToggleScript);
                    }));
                }
            }
            else
            {
                currentBody = body;
                currentStyle = style;
                ExecuteWebviewAction(new Action(() =>
                {
                    webView.NavigateToString(content);
                }));
            }
        }

        public void SetZoomLevel(int zoomLevel)
        {
            if (!IsInitialized()) return;
            double zoomFactor = ConvertToZoomFactor(zoomLevel);
            ExecuteWebviewAction(new Action(() =>
            {
                if (webView.ZoomFactor != zoomFactor)
                    webView.ZoomFactor = zoomFactor;
            }));
        }

        private double ConvertToZoomFactor(int zoomLevel)
        {
            return Convert.ToDouble(zoomLevel) / 100;
        }

        void OnWebBrowser_NavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            var navUri = e.Uri ?? string.Empty;

            // Allow same-document fragment navigations (#anchor links)
            if (navUri.Contains("#") && !navUri.StartsWith(LOCAL_FILE_PREFIX, StringComparison.OrdinalIgnoreCase))
                return;

            if (navUri.StartsWith("about:blank", StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel = true;
            }
            else if (navUri.StartsWith(LOCAL_FILE_PREFIX, StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel = true;
                var encodedPath = navUri.Substring(LOCAL_FILE_PREFIX.Length);
                var fragmentIdx = encodedPath.IndexOf('#');
                if (fragmentIdx >= 0) encodedPath = encodedPath.Substring(0, fragmentIdx);
                var localPath = Uri.UnescapeDataString(encodedPath).Replace('/', '\\');
                if (openLocalFileInNppAction != null && !string.IsNullOrEmpty(localPath))
                {
                    openLocalFileInNppAction(localPath);
                }
            }
            else if ((navUri.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                      navUri.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) &&
                     !navUri.StartsWith("https://" + ASSETS_HOST_NAME, StringComparison.OrdinalIgnoreCase))
            {
                // Open external web links in the user's default browser instead of navigating the preview panel away
                e.Cancel = true;
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(navUri) { UseShellExecute = true });
                }
                catch { }
            }
            else if (!navUri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                forceFullReload = true;
            }
        }

        public string GetRenderingEngineName()
        {
            return "EDGE";
        }

        private void ExecuteWebviewAction(Action action)
        {
            try
            {
                if (webView != null)
                    webView.Invoke(action);
            }
            catch
            {
            }
        }

        public bool IsInitialized()
        {
            return webViewInitialized && webView != null;
        }

        Dictionary<string, int> scrollYForFilename = new Dictionary<string, int>();
        bool blockScrollUpdates = true;

        private void WebView_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string message = e.TryGetWebMessageAsString();
            if (string.IsNullOrEmpty(message)) return;

            if (message.StartsWith("copyText;", StringComparison.Ordinal))
            {
                try
                {
                    var textToCopy = message.Substring("copyText;".Length);
                    if (!string.IsNullOrEmpty(textToCopy))
                    {
                        Clipboard.SetText(textToCopy);
                    }
                }
                catch
                {
                }
                return;
            }

            if (message.StartsWith("copyRich;", StringComparison.Ordinal))
            {
                try
                {
                    // Format: copyRich;<plainTextCharLen>;<plainText><htmlFragment>
                    var rest = message.Substring("copyRich;".Length);
                    var sep = rest.IndexOf(';');
                    if (sep > 0 && int.TryParse(rest.Substring(0, sep), out int textLen))
                    {
                        var payload = rest.Substring(sep + 1);
                        if (textLen >= 0 && textLen <= payload.Length)
                        {
                            var plainText = payload.Substring(0, textLen);
                            var htmlFragment = payload.Substring(textLen);
                            if (CopyRichAction != null)
                            {
                                CopyRichAction(htmlFragment, plainText);
                            }
                            else if (!string.IsNullOrEmpty(plainText))
                            {
                                Clipboard.SetText(plainText);
                            }
                        }
                    }
                }
                catch
                {
                }
                return;
            }

            if (message.StartsWith("copyImage;", StringComparison.Ordinal))
            {
                try
                {
                    var dataUrlOrBase64 = message.Substring("copyImage;".Length);
                    if (!string.IsNullOrEmpty(dataUrlOrBase64))
                    {
                        CopyImageBase64Action?.Invoke(dataUrlOrBase64);
                    }
                }
                catch
                {
                }
                return;
            }

            if (message.StartsWith("exportDocxXml;", StringComparison.Ordinal))
            {
                try
                {
                    var xml = message.Substring("exportDocxXml;".Length);
                    if (!string.IsNullOrEmpty(xml))
                    {
                        ExportDocxXmlAction?.Invoke(xml);
                    }
                }
                catch
                {
                }
                return;
            }

            if (message.StartsWith("saveImageData;", StringComparison.Ordinal))
            {
                try
                {
                    var dataUrl = message.Substring("saveImageData;".Length);
                    if (!string.IsNullOrEmpty(dataUrl))
                    {
                        SaveImageAction?.Invoke(dataUrl, true);
                    }
                }
                catch
                {
                }
                return;
            }

            if (message.StartsWith("saveImageSrc;", StringComparison.Ordinal))
            {
                try
                {
                    var src = message.Substring("saveImageSrc;".Length);
                    if (!string.IsNullOrEmpty(src))
                    {
                        src = ResolveVirtualUrlToLocalPath(src);
                        SaveImageAction?.Invoke(src, false);
                    }
                }
                catch
                {
                }
                return;
            }

            if (message.StartsWith("copyImageSrc;", StringComparison.Ordinal))
            {
                try
                {
                    var src = message.Substring("copyImageSrc;".Length);
                    if (!string.IsNullOrEmpty(src))
                    {
                        // Resolve virtual local file URL back to real disk path before handing off
                        if (src.StartsWith(LOCAL_FILE_PREFIX, StringComparison.OrdinalIgnoreCase))
                        {
                            var encodedPath = src.Substring(LOCAL_FILE_PREFIX.Length);
                            var fragmentIdx = encodedPath.IndexOf('#');
                            if (fragmentIdx >= 0) encodedPath = encodedPath.Substring(0, fragmentIdx);
                            src = Uri.UnescapeDataString(encodedPath).Replace('/', '\\');
                        }
                        CopyImageSourceAction?.Invoke(src);
                    }
                }
                catch
                {
                }
                return;
            }

            var splittedParams = message.Split(';');
            if (splittedParams.Length > 1)
            {
                string action = splittedParams[0];
                if (action == "scrollEndUpdate" && !blockScrollUpdates)
                {
                    try
                    {
                        var scrolly = int.Parse(splittedParams[1].Split('.')[0]);
                        if (!string.IsNullOrEmpty(currentDocumentPath))
                        {
                            scrollYForFilename[currentDocumentPath] = scrolly;
                        }
                    }
                    catch
                    {
                    }
                }
                else if (action == "checkboxToggle")
                {
                    try
                    {
                        int lineNo = int.Parse(splittedParams[1]);
                        CheckboxToggleAction?.Invoke(lineNo);
                    }
                    catch
                    {
                    }
                }
                else if (action == "radioToggle")
                {
                    try
                    {
                        int lineNo = int.Parse(splittedParams[1]);
                        RadioToggleAction?.Invoke(lineNo);
                    }
                    catch
                    {
                    }
                }
            }
        }

        public void CurrentDocumentRenamed(string newDocumentPath)
        {
            if (!string.IsNullOrEmpty(currentDocumentPath) && scrollYForFilename.ContainsKey(currentDocumentPath))
            {
                scrollYForFilename[newDocumentPath] = scrollYForFilename[currentDocumentPath];
                scrollYForFilename.Remove(currentDocumentPath);
            }

            currentDocumentPath = newDocumentPath;
        }

        public void StopScrollPositionTracking()
        {
            blockScrollUpdates = true;
        }

        public void ExportToPdf(string filePath)
        {
            if (!IsInitialized()) return;
            ExecuteWebviewAction(new Action(async () =>
            {
                await webView.CoreWebView2.PrintToPdfAsync(filePath);
            }));
        }

        public void CopySelection()
        {
            if (!IsInitialized()) return;
            ExecuteWebviewAction(new Action(async () =>
            {
                await webView.ExecuteScriptAsync("if(typeof window.nppCopySelection==='function'){window.nppCopySelection();}");
            }));
        }

        public void SelectAllContent()
        {
            if (!IsInitialized()) return;
            ExecuteWebviewAction(new Action(async () =>
            {
                await webView.ExecuteScriptAsync("if(typeof window.nppSelectAllContent==='function'){window.nppSelectAllContent();}");
            }));
        }

        public void RequestDocxSnapshot(bool formulasAsImages = false)
        {
            if (!IsInitialized()) return;
            ExecuteWebviewAction(new Action(async () =>
            {
                if (!formulasAsImages)
                {
                    await webView.ExecuteScriptAsync("if(typeof window.nppExportDocxSnapshot==='function'){window.nppExportDocxSnapshot(false);}");
                    return;
                }

                double savedZoom = webView.ZoomFactor;
                string savedScrollY = "0";
                try
                {
                    // Reset ZoomFactor to 1.0 and scroll to top so getBoundingClientRect()
                    // matches CDP Page.captureScreenshot clip coordinates 1:1 with zero offset.
                    savedScrollY = await webView.ExecuteScriptAsync("String(window.scrollY || window.pageYOffset || 0)");
                    savedScrollY = UnquoteJsString(savedScrollY);
                    if (Math.Abs(savedZoom - 1.0) > 0.001)
                    {
                        webView.ZoomFactor = 1.0;
                    }
                    await webView.ExecuteScriptAsync("window.scrollTo(0, 0);");
                    await webView.ExecuteScriptAsync("if(typeof window.nppSetFormulaCaptureMode==='function'){window.nppSetFormulaCaptureMode(true);}");
                    await Task.Delay(120);

                    var rectsRaw = await webView.ExecuteScriptAsync("typeof window.nppGetFormulaRects==='function' ? window.nppGetFormulaRects() : ''");
                    var rectsStr = UnquoteJsString(rectsRaw);

                    var pngListJs = new System.Text.StringBuilder("[");
                    if (!string.IsNullOrEmpty(rectsStr))
                    {
                        var lines = rectsStr.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        bool first = true;
                        foreach (var line in lines)
                        {
                            var parts = line.Split(',');
                            if (parts.Length >= 4 &&
                                double.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double x) &&
                                double.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double y) &&
                                double.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double w) &&
                                double.TryParse(parts[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double h) &&
                                w > 1 && h > 1)
                            {
                                var clipJson = string.Format(
                                    System.Globalization.CultureInfo.InvariantCulture,
                                    "{{\"format\":\"png\",\"captureBeyondViewport\":true,\"clip\":{{\"x\":{0:F2},\"y\":{1:F2},\"width\":{2:F2},\"height\":{3:F2},\"scale\":2}}}}",
                                    Math.Max(0, x - 3), Math.Max(0, y - 2), w + 6, h + 4);

                                string dataB64 = "";
                                try
                                {
                                    var shotJson = await webView.CoreWebView2.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", clipJson);
                                    dataB64 = ExtractJsonDataField(shotJson);
                                }
                                catch { }

                                if (!first) pngListJs.Append(',');
                                first = false;
                                if (!string.IsNullOrEmpty(dataB64))
                                {
                                    pngListJs.Append("'data:image/png;base64,").Append(dataB64).Append('\'');
                                }
                                else
                                {
                                    pngListJs.Append("null");
                                }
                            }
                            else
                            {
                                if (!first) pngListJs.Append(',');
                                first = false;
                                pngListJs.Append("null");
                            }
                        }
                    }
                    pngListJs.Append(']');

                    await webView.ExecuteScriptAsync("window.__nppFormulaPngs = " + pngListJs.ToString() + ";");
                    await webView.ExecuteScriptAsync("if(typeof window.nppSetFormulaCaptureMode==='function'){window.nppSetFormulaCaptureMode(false);}");
                    if (Math.Abs(savedZoom - 1.0) > 0.001) webView.ZoomFactor = savedZoom;
                    await webView.ExecuteScriptAsync("window.scrollTo(0, " + (string.IsNullOrEmpty(savedScrollY) ? "0" : savedScrollY) + ");");
                    await webView.ExecuteScriptAsync("if(typeof window.nppExportDocxSnapshot==='function'){window.nppExportDocxSnapshot(true);}");
                }
                catch
                {
                    try { await webView.ExecuteScriptAsync("if(typeof window.nppSetFormulaCaptureMode==='function'){window.nppSetFormulaCaptureMode(false);}"); } catch { }
                    try { if (Math.Abs(savedZoom - 1.0) > 0.001) webView.ZoomFactor = savedZoom; } catch { }
                    try { await webView.ExecuteScriptAsync("window.scrollTo(0, " + (string.IsNullOrEmpty(savedScrollY) ? "0" : savedScrollY) + ");"); } catch { }
                    await webView.ExecuteScriptAsync("if(typeof window.nppExportDocxSnapshot==='function'){window.nppExportDocxSnapshot(false);}");
                }
            }));
        }

        private static string UnquoteJsString(string jsResult)
        {
            if (string.IsNullOrEmpty(jsResult) || jsResult == "null") return string.Empty;
            if (jsResult.Length >= 2 && jsResult[0] == '"' && jsResult[jsResult.Length - 1] == '"')
            {
                jsResult = jsResult.Substring(1, jsResult.Length - 2);
            }
            return jsResult.Replace("\\n", "\n").Replace("\\r", "\r").Replace("\\\"", "\"").Replace("\\\\", "\\");
        }

        private static string ExtractJsonDataField(string json)
        {
            if (string.IsNullOrEmpty(json)) return string.Empty;
            const string key = "\"data\":\"";
            int idx = json.IndexOf(key, StringComparison.Ordinal);
            if (idx < 0) return string.Empty;
            int start = idx + key.Length;
            int end = json.IndexOf('"', start);
            if (end <= start) return string.Empty;
            return json.Substring(start, end - start);
        }

        public string ResolveVirtualUrlToLocalPath(string url)
        {
            if (string.IsNullOrEmpty(url)) return url;
            if (url.StartsWith(LOCAL_FILE_PREFIX, StringComparison.OrdinalIgnoreCase))
            {
                var encodedPath = url.Substring(LOCAL_FILE_PREFIX.Length);
                var fragmentIdx = encodedPath.IndexOf('#');
                if (fragmentIdx >= 0) encodedPath = encodedPath.Substring(0, fragmentIdx);
                return Uri.UnescapeDataString(encodedPath).Replace('/', '\\');
            }
            return url;
        }
    }
}
