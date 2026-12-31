using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace YesMarkdown.Forms
{
    public partial class AboutForm : Form
    {
        private const string RepoUrl = "https://github.com/woodlyer/YesMarkdown";
        private const string IssuesUrl = "https://github.com/woodlyer/YesMarkdown/issues";

        private const string AboutDialogText =
                "YesMarkdown for Notepad++\r\n\r\n" +
                "Version {0}\r\n" +
                "Modern offline-first Markdown preview and export plugin for Notepad++.\r\n\r\n" +
                "Project (GitHub): " + RepoUrl + "\r\n" +
                "Issues / Feedback: " + IssuesUrl + "\r\n\r\n" +
                "Based on NppMarkdownPanel (https://github.com/mohzy83/NppMarkdownPanel) by Moritz Hasse.\r\n" +
                "License: MIT License\r\n\r\n" +
                "Third-Party Libraries:\r\n" +
                "- Markdig 1.3.2 (BSD-2-Clause)\r\n" +
                "- KaTeX 0.16.11 (MIT)\r\n" +
                "- Mermaid 13.0.0 (MIT)\r\n" +
                "- highlight.js 11.13.0 (BSD-3-Clause)\r\n" +
                "- Microsoft Edge WebView2 SDK\r\n" +
                "- HtmlSanitizer / AngleSharp (MIT)\r\n" +
                "- ColorCode Portable / github-markdown-css (MIT)\r\n" +
                "- NotepadPlusPlusPluginPack.Net";

        public AboutForm()
        {
            InitializeComponent();
            var versionString = "0.X";
            try
            {
                Version version = Assembly.GetExecutingAssembly().GetName().Version;
                versionString = version.ToString();
            }
            catch (Exception) { }
            tbAbout.Text = string.Format(AboutDialogText, versionString);
            btnOk.Focus();
            this.ActiveControl = btnOk;
        }

        private static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch { }
        }

        private void linkRepo_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            OpenUrl(RepoUrl);
        }

        private void linkIssues_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            OpenUrl(IssuesUrl);
        }
    }
}
