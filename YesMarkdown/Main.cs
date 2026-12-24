using Kbg.NppPluginNET.PluginInfrastructure;
using System.IO;
using System.Reflection;
using System;
using System.Linq;

namespace YesMarkdown
{
    class Main
    {

        // PluginName is used as npp plugin's menu entry
        public const string PluginName = "YesMarkdown";
        // Modulename is used as config name (ini-file) and as _nppTbData.pszModuleName
        public const string ModuleName = "YesMarkdown";
        public const string PluginTitle = "YesMarkdown";
        private static YesMarkdownController mdpanel = new YesMarkdownController();

        public static void OnNotification(ScNotification notification)
        {
            mdpanel.OnNotification(notification);
        }

        internal static void CommandMenuInit()
        {
            mdpanel.InitCommandMenu();
        }

        internal static void SetToolBarIcon()
        {
            mdpanel.SetToolBarIcon();
        }

        internal static void PluginCleanUp()
        {
            mdpanel.PluginCleanUp();
            mdpanel.Dispose();

        }



    }
}