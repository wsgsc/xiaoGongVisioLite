using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using Microsoft.Win32;
namespace XiaoGong
{
    internal interface IRegistryStore
    {
        string GetValue(string subKeyPath, string valueName);
        void SetValue(string subKeyPath, string valueName, string value);
    }
    internal sealed class CurrentUserRegistryStore : IRegistryStore
    {
        public string GetValue(string subKeyPath, string valueName)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(subKeyPath, false))
                return key == null ? null : key.GetValue(valueName ?? "") as string;
        }
        public void SetValue(string subKeyPath, string valueName, string value)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(subKeyPath))
            {
                if (key == null) throw new IOException("无法创建注册表项：" + subKeyPath);
                key.SetValue(valueName ?? "", value ?? "", RegistryValueKind.String);
            }
        }
    }
    internal sealed class FileAssociation
    {
        public const string Extension = ".vsdx";
        public const string ProgId = "XiaoGong.VisioLite.vsdx";
        public const string RegisteredAppKey = "XiaoGongVisioLite";
        public const string AppDisplayName = "小龚VisioLite";
        public const string AppDescription = "适用于 Windows 10/11 的本地 VSDX 阅读与轻量编辑程序";
        public const string TypeDescription = "Visio 图表 (.vsdx)";
        public const string ContentType = "application/vnd.ms-visio.drawing";
        public const string CapabilitiesPath = @"Software\XiaoGongVisioLite\Capabilities";
        public const string SettingsDeepLink = "ms-settings:defaultapps?registeredAppUser=" + RegisteredAppKey;
        public const string SettingsFallbackUri = "ms-settings:defaultapps";
        const int AssocStrExecutable = 2;
        const int ShcneAssocChanged = 0x08000000;
        const uint ShcnfIdList = 0;
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int AssocQueryStringW(int flags, int str, string assoc, string extra, StringBuilder output, ref uint length);
        [DllImport("shell32.dll")]
        static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
        readonly IRegistryStore store;
        readonly Func<string> queryAssociatedExecutable;
        readonly Action notifyShell;
        readonly Func<string, bool> launchUri;
        public string ReaderExecutablePath { get; private set; }
        public string ExecutablePath { get; private set; }
        public FileAssociation(
            string readerExecutablePath = null,
            IRegistryStore store = null,
            Func<string> queryAssociatedExecutable = null,
            Action notifyShell = null,
            Func<string, bool> launchUri = null)
        {
            // In-memory assemblies have no location; associations must name the native host EXE.
            string rawReader = readerExecutablePath;
            if (String.IsNullOrWhiteSpace(rawReader))
                using (var process = Process.GetCurrentProcess()) rawReader = process.MainModule.FileName;
            ReaderExecutablePath = Path.GetFullPath(rawReader);
            ExecutablePath = ResolveTargetExecutable(ReaderExecutablePath);
            this.store = store ?? new CurrentUserRegistryStore();
            this.queryAssociatedExecutable = queryAssociatedExecutable ?? (() => QueryAssociatedExecutable(Extension));
            this.notifyShell = notifyShell ?? (() => SHChangeNotify(ShcneAssocChanged, ShcnfIdList, IntPtr.Zero, IntPtr.Zero));
            this.launchUri = launchUri ?? LaunchSystemUri;
        }
        public static string ResolveTargetExecutable(string readerExecutablePath)
        {
            return Path.GetFullPath(readerExecutablePath);
        }
        public bool IsDefaultReader()
        {
            try
            {
                string current = NormalizePath(queryAssociatedExecutable());
                if (current == null) return false;
                return String.Equals(current, ExecutablePath, StringComparison.OrdinalIgnoreCase)
                    || String.Equals(current, ReaderExecutablePath, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }
        public bool Register()
        {
            ExecutablePath = ResolveTargetExecutable(ReaderExecutablePath);
            string icon = ExecutablePath + ",0";
            string command = "\"" + ExecutablePath + "\" \"%1\"";
            string progIdRoot = @"Software\Classes\" + ProgId;
            string appKeyRoot = @"Software\Classes\Applications\" + Path.GetFileName(ExecutablePath);
            string extRoot = @"Software\Classes\" + Extension;
            try
            {
                store.SetValue(progIdRoot, "", TypeDescription);
                store.SetValue(progIdRoot, "FriendlyTypeName", TypeDescription);
                store.SetValue(progIdRoot + @"\DefaultIcon", "", icon);
                store.SetValue(progIdRoot + @"\Application", "ApplicationName", AppDisplayName);
                store.SetValue(progIdRoot + @"\Application", "ApplicationDescription", AppDescription);
                store.SetValue(progIdRoot + @"\Application", "ApplicationCompany", AppDisplayName);
                store.SetValue(progIdRoot + @"\Application", "ApplicationIcon", icon);
                store.SetValue(progIdRoot + @"\shell\open", "FriendlyAppName", AppDisplayName);
                store.SetValue(progIdRoot + @"\shell\open\command", "", command);

                if (String.IsNullOrWhiteSpace(store.GetValue(extRoot, "")))
                    store.SetValue(extRoot, "", ProgId);
                if (String.IsNullOrWhiteSpace(store.GetValue(extRoot, "Content Type")))
                    store.SetValue(extRoot, "Content Type", ContentType);
                store.SetValue(extRoot + @"\OpenWithProgids", ProgId, "");

                store.SetValue(appKeyRoot, "FriendlyAppName", AppDisplayName);
                store.SetValue(appKeyRoot + @"\DefaultIcon", "", icon);
                store.SetValue(appKeyRoot + @"\SupportedTypes", Extension, "");
                store.SetValue(appKeyRoot + @"\shell\open\command", "", command);

                store.SetValue(CapabilitiesPath, "ApplicationName", AppDisplayName);
                store.SetValue(CapabilitiesPath, "ApplicationDescription", AppDescription);
                store.SetValue(CapabilitiesPath, "ApplicationIcon", icon);
                store.SetValue(CapabilitiesPath + @"\FileAssociations", Extension, ProgId);
                store.SetValue(@"Software\RegisteredApplications", RegisteredAppKey, CapabilitiesPath);
            }
            catch (UnauthorizedAccessException ex) { throw new InvalidOperationException("无法写入当前用户的文件关联注册表项：" + ex.Message, ex); }
            catch (SecurityException ex) { throw new InvalidOperationException("无法写入当前用户的文件关联注册表项：" + ex.Message, ex); }
            catch (IOException ex) { throw new InvalidOperationException("无法写入当前用户的文件关联注册表项：" + ex.Message, ex); }
            notifyShell();
            return IsDefaultReader();
        }
        public bool OpenDefaultAppsSettings()
        {
            if (launchUri(SettingsDeepLink)) return true;
            return launchUri(SettingsFallbackUri);
        }
        static string NormalizePath(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) return null;
            try { return Path.GetFullPath(path.Trim().Trim('"')); }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (PathTooLongException) { return null; }
        }
        static string QueryAssociatedExecutable(string extension)
        {
            uint length = 1024;
            var buffer = new StringBuilder((int)length);
            int hr = AssocQueryStringW(0, AssocStrExecutable, extension, "open", buffer, ref length);
            if (hr == 1 && length > 0 && length <= 32768)
            {
                buffer = new StringBuilder((int)length);
                hr = AssocQueryStringW(0, AssocStrExecutable, extension, "open", buffer, ref length);
            }
            return hr == 0 ? buffer.ToString() : null;
        }
        static bool LaunchSystemUri(string uri)
        {
            try
            {
                Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
                return true;
            }
            catch (Exception) { return false; }
        }
    }
}
