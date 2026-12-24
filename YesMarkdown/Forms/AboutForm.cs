using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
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

        private const string AboutDialogText =
                "YesMarkdown for Notepad++\r\n\r\nVersion {0}\r\n\r\nModern offline-first Markdown preview and export plugin for Notepad++.\r\n\r\nBased on NppMarkdownPanel (https://github.com/mohzy83/NppMarkdownPanel) by Moritz Hasse.\r\nLicense: MIT License\r\n\r\nThird-Party Libraries:\r\n\r\n" +
                "- Markdig 1.3.2 (BSD-2-Clause)\r\n" +
                "- KaTeX 0.16.11 (MIT)\r\n" +
                "- Mermaid 11.4.1 (MIT)\r\n" +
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

    }
}
