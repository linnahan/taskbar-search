using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace TaskbarSearch
{
    public sealed class ResultItem
    {
        public string Title;
        public string Subtitle;
        public string Kind;       // app / setting / file / folder / info / error
        public string Target;
        public bool IsFolder;

        public ResultItem(string title, string subtitle, string kind, string target)
        {
            Title = title;
            Subtitle = subtitle;
            Kind = kind;
            Target = target;
        }
    }

    public static class SearchEngine
    {
        public const int MaxFileResults = 500;

        // Set by the most recent Search() call so the results header can report
        // truncation accurately (apps/settings are counted separately from files).
        public static int LastFileResultCount;
        public static bool LastFileResultsTruncated;

        // Front-end / asset / build leftovers that are almost never what is being
        // looked for in a file search.  Searching the extension itself (e.g. "js",
        // "*.svg", ".css") still returns these files.
        private static readonly string[] ExcludedAssetExtensions = new string[]
        {
            // script / web / asset leftovers
            ".js", ".mjs", ".cjs", ".jsx", ".ts", ".tsx", ".vue", ".svelte",
            ".map", ".css", ".scss", ".sass", ".less", ".styl",
            ".svg", ".woff", ".woff2", ".eot", ".ttf", ".ttc", ".otf", ".ico", ".icns", ".cur",
            ".pak", ".crx", ".crx3", ".sig",
            // compiled / developer by-products
            ".pyc", ".pyo", ".class", ".wasm", ".pdb", ".lib", ".exp", ".ilk", ".obj", ".o", ".a", ".so",
            ".pyd", ".dylib", ".node", ".jar", ".war", ".ear", ".pom",
            ".vsidx", ".suo", ".user", ".nupkg", ".snk", ".tlog",
            ".h", ".hpp", ".c", ".cpp", ".cc", ".cxx", ".cs", ".java",
            // Windows internals, telemetry, resources and UI markup
            ".tlg", ".etl", ".evt", ".evtx", ".blf", ".regtrans-ms", ".log1", ".log2", ".dll", ".mui", ".cat", ".mum", ".man",
            ".mof", ".mfl", ".inf", ".inf_loc", ".pnf", ".pf", ".manifest", ".pri", ".winmd", ".xaml", ".xbf", ".xamlx", ".resources", ".res",
            ".sys", ".drv", ".ocx", ".cpl", ".scr", ".ax", ".tlb", ".olb",
            ".msstyles", ".theme", ".cab", ".msu", ".msp",
            // misc system / cache / misc
            ".info", ".dmp", ".tmp"
        };

        private sealed class SettingEntry
        {
            public string Title;
            public string Keywords;
            public string Target;

            public SettingEntry(string title, string keywords, string target)
            {
                Title = title;
                Keywords = keywords;
                Target = target;
            }
        }

        private sealed class Scored
        {
            public int Score;
            public ResultItem Item;
        }

        private static readonly object AppLock = new object();
        private static List<ResultItem> _apps;

        private static readonly SettingEntry[] Settings = new SettingEntry[]
        {
            new SettingEntry("Windows 设置", "设置 控制面板 系统 配置", "ms-settings:"),
            new SettingEntry("显示", "屏幕 分辨率 缩放 亮度 夜间模式 显示 多显示器", "ms-settings:display"),
            new SettingEntry("声音", "音量 扬声器 麦克风 输出 输入 音频", "ms-settings:sound"),
            new SettingEntry("通知和操作", "通知 快捷操作 操作中心", "ms-settings:notifications"),
            new SettingEntry("专注助手", "专注 免打扰", "ms-settings:quietmomentshome"),
            new SettingEntry("电源和睡眠", "电源 睡眠 休眠 屏幕关闭 电池", "ms-settings:powersleep"),
            new SettingEntry("电池", "电池 省电", "ms-settings:batterysaver"),
            new SettingEntry("存储", "磁盘 空间 清理 存储", "ms-settings:storagesense"),
            new SettingEntry("多任务", "虚拟桌面 窗口 贴靠", "ms-settings:multitasking"),
            new SettingEntry("投影到此电脑", "投影 显示器 无线", "ms-settings:project"),
            new SettingEntry("剪贴板", "剪贴板 复制 粘贴", "ms-settings:clipboard"),
            new SettingEntry("远程桌面", "远程 远程桌面 RDP", "ms-settings:remotedesktop"),
            new SettingEntry("关于", "系统信息 版本 设备规格 关于", "ms-settings:about"),
            new SettingEntry("网络和 Internet", "网络 Internet 上网 WLAN Wi-Fi 以太网 代理 VPN 拨号", "ms-settings:network"),
            new SettingEntry("WLAN", "Wi-Fi 无线 网络 WLAN", "ms-settings:network-wifi"),
            new SettingEntry("以太网", "有线 网络 以太网", "ms-settings:network-ethernet"),
            new SettingEntry("拨号", "宽带 连接 拨号", "ms-settings:network-dialup"),
            new SettingEntry("VPN", "VPN 虚拟专用网络", "ms-settings:network-vpn"),
            new SettingEntry("代理", "代理 网络", "ms-settings:network-proxy"),
            new SettingEntry("应用和功能", "应用 软件 卸载 安装 程序", "ms-settings:appsfeatures"),
            new SettingEntry("默认应用", "默认 浏览器 打开方式", "ms-settings:defaultapps"),
            new SettingEntry("启动", "开机 自启 启动项", "ms-settings:startupapps"),
            new SettingEntry("可选功能", "功能 可选 添加", "ms-settings:optionalfeatures"),
            new SettingEntry("账户", "用户 登录 账户信息 账户", "ms-settings:yourinfo"),
            new SettingEntry("登录选项", "密码 PIN 指纹 人脸 登录", "ms-settings:signinoptions"),
            new SettingEntry("日期和时间", "时间 日期 时区", "ms-settings:dateandtime"),
            new SettingEntry("区域", "语言 格式 地区 区域", "ms-settings:regionformatting"),
            new SettingEntry("语言", "输入法 键盘 中文 语言", "ms-settings:regionlanguage"),
            new SettingEntry("语音", "语音识别 麦克风 语音", "ms-settings:speech"),
            new SettingEntry("游戏", "Xbox Game Bar 游戏模式 游戏", "ms-settings:gaming-gamebar"),
            new SettingEntry("轻松使用", "辅助功能 放大镜 高对比度 鼠标键 轻松使用", "ms-settings:easeofaccess"),
            new SettingEntry("鼠标", "指针 光标 滚轮 双击速度 鼠标", "ms-settings:mousetouchpad"),
            new SettingEntry("触摸板", "触摸板", "ms-settings:devices-touchpad"),
            new SettingEntry("键盘", "键盘 重复 延迟 屏幕键盘", "ms-settings:typing"),
            new SettingEntry("打印机和扫描仪", "打印机 扫描仪", "ms-settings:printers"),
            new SettingEntry("蓝牙和其他设备", "蓝牙 添加设备 鼠标 键盘 USB 设备", "ms-settings:bluetooth"),
            new SettingEntry("USB", "USB 设备", "ms-settings:usb"),
            new SettingEntry("任务栏", "任务栏 搜索框 图标 通知区域", "ms-settings:taskbar"),
            new SettingEntry("颜色", "主题 深色 浅色 透明度 颜色", "ms-settings:colors"),
            new SettingEntry("主题", "壁纸 背景 锁屏 屏幕保护 主题", "ms-settings:themes"),
            new SettingEntry("锁屏界面", "锁屏 屏幕保护", "ms-settings:lockscreen"),
            new SettingEntry("背景", "壁纸 图片 幻灯片 背景", "ms-settings:personalization-background"),
            new SettingEntry("更新和安全", "Windows 更新 更新 安全 Windows Defender 更新和安全", "ms-settings:windowsupdate"),
            new SettingEntry("备份", "文件历史 备份", "ms-settings:backup"),
            new SettingEntry("恢复", "重置 还原 高级启动 恢复", "ms-settings:recovery"),
            new SettingEntry("激活", "激活 产品密钥", "ms-settings:activation"),
            new SettingEntry("Windows 安全中心", "安全 Defender 防火墙 病毒 安全中心", "ms-settings:windowsdefender"),
            new SettingEntry("隐私", "权限 相机 位置 麦克风 诊断 隐私", "ms-settings:privacy"),
            new SettingEntry("控制面板", "控制面板 系统工具", "control.exe"),
            new SettingEntry("程序和功能", "卸载程序 程序和功能 软件", "appwiz.cpl"),
            new SettingEntry("电源选项", "电源 计划 高性能 平衡 节能", "powercfg.cpl"),
            new SettingEntry("系统属性", "系统属性 环境变量 高级系统设置 计算机名", "sysdm.cpl"),
            new SettingEntry("设备管理器", "设备 驱动 设备管理器", "devmgmt.msc"),
            new SettingEntry("服务", "服务 后台服务", "services.msc"),
            new SettingEntry("磁盘管理", "磁盘 分区 磁盘管理", "diskmgmt.msc"),
            new SettingEntry("系统信息", "系统信息 硬件 配置", "msinfo32.exe"),
            new SettingEntry("事件查看器", "事件 日志 事件查看器", "eventvwr.msc"),
            new SettingEntry("资源监视器", "资源 监控 资源监视器", "resmon.exe"),
            new SettingEntry("注册表编辑器", "注册表 regedit", "regedit.exe")
        };

        public static List<ResultItem> Search(string rawQuery)
        {
            List<ResultItem> output = new List<ResultItem>();
            string q = (rawQuery == null ? "" : rawQuery.Trim());
            if (q.Length == 0) return output;

            string[] terms = q.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            string qLower = q.ToLowerInvariant();

            List<ResultItem> apps = SearchSimple(GetApps(), terms, qLower, 6, false);
            for (int i = 0; i < apps.Count; i++) output.Add(apps[i]);

            List<ResultItem> settings = SearchSettings(terms, qLower, 6);
            for (int i = 0; i < settings.Count; i++) output.Add(settings[i]);

            int maxFiles = MaxFileResults;
            int err;
            List<ResultItem> files = SearchFiles(q, maxFiles, out err);
            LastFileResultCount = files.Count;
            LastFileResultsTruncated = (err == 0 && files.Count >= maxFiles);
            for (int i = 0; i < files.Count; i++) output.Add(files[i]);

            if (err != 0)
            {
                output.Add(new ResultItem("文件搜索暂不可用", "Everything 索引服务未就绪（错误码 " + err + "），请稍候重试", "info", ""));
            }
            else if (output.Count == 0)
            {
                output.Add(new ResultItem("没有找到匹配项", "试试更短的文件名关键词，或输入应用/设置名称", "info", ""));
            }
            return output;
        }

        private static List<ResultItem> SearchSimple(List<ResultItem> source, string[] terms, string qLower, int limit, bool isSetting)
        {
            List<Scored> scored = new List<Scored>();
            for (int i = 0; i < source.Count; i++)
            {
                ResultItem it = source[i];
                if (MatchesAll(it.Title, terms) == false) continue;
                string titleLower = it.Title.ToLowerInvariant();
                int score = 2;
                if (titleLower.StartsWith(qLower)) score = 0;
                else if (titleLower.StartsWith(terms[0].ToLowerInvariant())) score = 1;
                Scored s = new Scored();
                s.Score = score * 1000 + it.Title.Length;
                s.Item = it;
                scored.Add(s);
            }
            scored.Sort(CompareScored);
            List<ResultItem> result = new List<ResultItem>();
            for (int i = 0; i < scored.Count && i < limit; i++) result.Add(scored[i].Item);
            return result;
        }

        private static List<ResultItem> SearchSettings(string[] terms, string qLower, int limit)
        {
            List<Scored> scored = new List<Scored>();
            for (int i = 0; i < Settings.Length; i++)
            {
                SettingEntry e = Settings[i];
                string hay = e.Title + " " + e.Keywords;
                if (MatchesAll(hay, terms) == false) continue;
                string titleLower = e.Title.ToLowerInvariant();
                int score = 2;
                if (titleLower.StartsWith(qLower)) score = 0;
                else if (titleLower.StartsWith(terms[0].ToLowerInvariant())) score = 1;
                string subtitle = e.Target.StartsWith("ms-settings:") ? "设置" : "系统工具";
                Scored s = new Scored();
                s.Score = score * 1000 + e.Title.Length;
                s.Item = new ResultItem(e.Title, subtitle, "setting", e.Target);
                scored.Add(s);
            }
            scored.Sort(CompareScored);
            List<ResultItem> result = new List<ResultItem>();
            for (int i = 0; i < scored.Count && i < limit; i++) result.Add(scored[i].Item);
            return result;
        }

        private static bool MatchesAll(string text, string[] terms)
        {
            string lower = text.ToLowerInvariant();
            for (int i = 0; i < terms.Length; i++)
            {
                if (lower.IndexOf(terms[i].ToLowerInvariant(), StringComparison.Ordinal) < 0) return false;
            }
            return true;
        }

        private static int CompareScored(Scored a, Scored b)
        {
            return a.Score.CompareTo(b.Score);
        }

        private static List<ResultItem> SearchFiles(string query, int maxResults, out int error)
        {
            List<ResultItem> result = new List<ResultItem>();
            List<ResultItem> folders = new List<ResultItem>();
            error = 0;
            try
            {
                EverythingApi.Everything_Reset();
                EverythingApi.Everything_SetSearchW(query);
                EverythingApi.Everything_SetMatchPath(false);
                EverythingApi.Everything_SetMatchCase(false);
                EverythingApi.Everything_SetMatchWholeWord(false);
                EverythingApi.Everything_SetRegex(false);
                EverythingApi.Everything_SetSort(1); // name ascending
                EverythingApi.Everything_SetMax(2000);
                // Only name and full path are actually used below.  Requesting size /
                // date / attributes makes Everything read those values from disk for
                // every hit (the index is configured with index_attributes=0); with
                // 300-plus hits that turns each keystroke into thousands of random HDD
                // reads.  Keep the request to in-memory index data only.
                EverythingApi.Everything_SetRequestFlags(EverythingApi.RequestFileName | EverythingApi.RequestFullPath);
                if (EverythingApi.Everything_QueryW(true) == false)
                {
                    error = (int)EverythingApi.Everything_GetLastError();
                    if (error == 0) error = EverythingApi.ErrorIpc;
                    return result;
                }
                uint count = EverythingApi.Everything_GetNumResults();
                for (uint i = 0; i < count; i++)
                {
                    StringBuilder sb = new StringBuilder(1024);
                    uint len = EverythingApi.Everything_GetResultFullPathNameW(i, sb, (uint)sb.Capacity);
                    string path = sb.ToString();
                    if (path.Length == 0) continue;
                    if (IsNoisePath(path)) continue;
                    bool isFolder = EverythingApi.Everything_IsFolderResult(i);
                    if (isFolder == false && IsExcludedAsset(path, query)) continue;
                    string title;
                    string parent;
                    try
                    {
                        string trimmed = path.TrimEnd('\\');
                        title = Path.GetFileName(trimmed);
                        parent = Path.GetDirectoryName(trimmed);
                    }
                    catch
                    {
                        title = path;
                        parent = "";
                    }
                    if (string.IsNullOrEmpty(title)) title = path;
                    if (parent == null) parent = "";
                    string subtitle = parent.Length == 0 ? "文件" : parent;
                    string resolvedKind = isFolder ? "folder" : (IsExecutableKind(path) ? "app" : "file");
                    ResultItem item = new ResultItem(title, subtitle, resolvedKind, path);
                    item.IsFolder = isFolder;
                    if (isFolder) folders.Add(item);
                    else result.Add(item);
                }
                for (int i = 0; i < folders.Count && result.Count < maxResults; i++) result.Add(folders[i]);
                if (result.Count > maxResults) result.RemoveRange(maxResults, result.Count - maxResults);
            }
            catch (Exception ex)
            {
                error = -1;
                result.Clear();
                System.Diagnostics.Trace.WriteLine(ex.ToString());
            }
            return result;
        }

        private static bool IsNoisePath(string path)
        {
            string p = path.ToLowerInvariant();
            if (p.IndexOf("\\$recycle.bin\\") >= 0) return true;
            if (p.IndexOf("\\windows\\winsxs\\") >= 0) return true;
            if (p.IndexOf("\\windows\\servicing\\") >= 0) return true;
            if (p.IndexOf("\\windows\\installer\\") >= 0) return true;
            if (p.IndexOf("\\windows\\temp\\") >= 0) return true;
            if (p.IndexOf("\\appdata\\local\\temp\\") >= 0) return true;
            if (p.IndexOf("\\system32\\config\\systemprofile\\") >= 0) return true;
            if (p.IndexOf("\\programdata\\package cache\\") >= 0) return true;
            if (p.IndexOf("\\win10-migration\\backup\\") >= 0) return true;
            if (p.IndexOf("\\win10-migration\\installers\\") >= 0) return true;
            if (p.IndexOf("\\win10-migration\\logs\\") >= 0) return true;
            if (p.IndexOf("\\win10-migration\\scripts\\") >= 0) return true;
            if (p.IndexOf("\\node_modules\\") >= 0) return true;
            if (p.IndexOf("\\.git\\") >= 0) return true;
            if (p.IndexOf("\\__pycache__\\") >= 0) return true;
            return false;
        }

        private static bool IsExcludedAsset(string path, string query)
        {
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext)) return false;
            ext = ext.ToLowerInvariant();
            bool known = false;
            for (int i = 0; i < ExcludedAssetExtensions.Length; i++)
            {
                if (ExcludedAssetExtensions[i] == ext) { known = true; break; }
            }
            if (known == false) return false;
            // Explicitly asking for that type (js / .js / *.js / svg ...) bypasses
            // the filter, so the filter does not make a type impossible to find.
            string bare = ext.Substring(1);
            string[] tokens = query.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                string t = tokens[i].Trim().Trim('*').TrimStart('.').ToLowerInvariant();
                if (t == bare) return false;
            }
            return true;
        }

        // Executable programs and shortcuts requested explicitly (for example
        // "Reader.exe") should be presented as applications, not as generic files.
        private static bool IsExecutableKind(string path)
        {
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext)) return false;
            switch (ext.ToLowerInvariant())
            {
                case ".exe":
                case ".com":
                case ".bat":
                case ".cmd":
                case ".msc":
                case ".lnk":
                case ".url":
                case ".appref-ms":
                    return true;
                default:
                    return false;
            }
        }

        private static List<ResultItem> GetApps()
        {
            lock (AppLock)
            {
                if (_apps == null) _apps = BuildApps();
                return _apps;
            }
        }

        private static List<ResultItem> BuildApps()
        {
            List<ResultItem> list = new List<ResultItem>();
            Dictionary<string, bool> seen = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            string[] dirs = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                Environment.GetFolderPath(Environment.SpecialFolder.StartMenu)
            };
            string[] patterns = new string[] { "*.lnk", "*.url", "*.appref-ms" };
            for (int d = 0; d < dirs.Length; d++)
            {
                string dir = dirs[d];
                if (string.IsNullOrEmpty(dir) || Directory.Exists(dir) == false) continue;
                Stack<string> pending = new Stack<string>();
                pending.Push(dir);
                while (pending.Count > 0)
                {
                    string cur = pending.Pop();
                    string[] subDirs = null;
                    try { subDirs = Directory.GetDirectories(cur); } catch { subDirs = null; }
                    if (subDirs != null)
                    {
                        for (int sd = 0; sd < subDirs.Length; sd++) pending.Push(subDirs[sd]);
                    }
                    for (int p = 0; p < patterns.Length; p++)
                    {
                        string[] files;
                        try { files = Directory.GetFiles(cur, patterns[p]); } catch { continue; }
                        for (int i = 0; i < files.Length; i++)
                        {
                            string path = files[i];
                            string name = Path.GetFileNameWithoutExtension(path);
                            if (string.IsNullOrEmpty(name)) continue;
                            string lower = name.ToLowerInvariant();
                            if (lower.Contains("卸载") || lower.Contains("uninstall") || lower.Contains("readme") || lower.Contains("帮助") || lower.Contains("help") || lower.Contains("license") || lower.Contains("许可证")) continue;
                            if (seen.ContainsKey(name)) continue;
                            seen[name] = true;
                            list.Add(new ResultItem(name, "应用", "app", path));
                        }
                    }
                }
            }
            AddApp(list, seen, "计算器", "calc.exe");
            AddApp(list, seen, "记事本", "notepad.exe");
            AddApp(list, seen, "画图", "mspaint.exe");
            AddApp(list, seen, "任务管理器", "taskmgr.exe");
            AddApp(list, seen, "命令提示符", "cmd.exe");
            AddApp(list, seen, "资源管理器", "explorer.exe");
            AddApp(list, seen, "截图工具", "snippingtool.exe");
            return list;
        }

        private static void AddApp(List<ResultItem> list, Dictionary<string, bool> seen, string title, string target)
        {
            if (seen.ContainsKey(title)) return;
            seen[title] = true;
            list.Add(new ResultItem(title, "应用", "app", target));
        }

        public static void Activate(ResultItem item)
        {
            if (item == null) return;
            if (item.Kind == "info" || item.Kind == "error") return;
            if (string.IsNullOrEmpty(item.Target)) return;
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = item.Target;
            psi.UseShellExecute = true;
            try
            {
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                LogError(item.Target, ex);
            }
        }

        // Resolve an item target to a real file or directory that exists on disk.
        // Full paths (search results) and PATH-resolved built-ins (notepad.exe,
        // control.exe, ...) are supported; shell/URI targets return null.
        public static string ResolveLocalPath(string target)
        {
            if (string.IsNullOrEmpty(target)) return null;
            string t = target.Trim();
            if (t.Length >= 2 && t[0] == '"' && t[t.Length - 1] == '"') t = t.Substring(1, t.Length - 2);
            if (t.Length == 0) return null;
            if (t.IndexOf("://", StringComparison.Ordinal) >= 0) return null;
            if (t.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase)) return null;
            if (t.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) return null;
            if (t.StartsWith("::", StringComparison.Ordinal)) return null;
            try
            {
                if (File.Exists(t)) return Path.GetFullPath(t);
                if (Directory.Exists(t)) return Path.GetFullPath(t);
                if (Path.IsPathRooted(t)) return null;
            }
            catch { return null; }
            if (t.IndexOf('\\') >= 0 || t.IndexOf('/') >= 0) return null;
            try
            {
                string sys = Environment.SystemDirectory;
                string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                string[] fixedDirs = new string[] { sys, win, Path.Combine(win, "SysWOW64") };
                for (int i = 0; i < fixedDirs.Length; i++)
                {
                    string p = Path.Combine(fixedDirs[i], t);
                    if (File.Exists(p) || Directory.Exists(p)) return Path.GetFullPath(p);
                }
                string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
                string[] dirs = pathEnv.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < dirs.Length; i++)
                {
                    string d = dirs[i].Trim().Trim('"');
                    if (d.Length == 0) continue;
                    try
                    {
                        string p = Path.Combine(d, t);
                        if (File.Exists(p) || Directory.Exists(p)) return Path.GetFullPath(p);
                    }
                    catch { }
                }
            }
            catch { }
            return null;
        }

        // Open Explorer with the target item selected (or the target folder opened
        // when it is a drive root). Returns false when there is no local file/folder.
        public static bool OpenFileLocation(ResultItem item)
        {
            if (item == null) return false;
            if (item.Kind == "info" || item.Kind == "error") return false;
            string path = ResolveLocalPath(item.Target);
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                string args;
                if (Directory.Exists(path))
                {
                    string parent = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent) &&
                        !string.Equals(parent, path, StringComparison.OrdinalIgnoreCase))
                    {
                        args = "/select,\"" + path + "\"";
                    }
                    else
                    {
                        args = "\"" + path + "\"";
                    }
                }
                else
                {
                    args = "/select,\"" + path + "\"";
                }
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "explorer.exe";
                psi.Arguments = args;
                psi.UseShellExecute = true;
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                LogError(item.Target, ex);
                return false;
            }
        }

        private static void LogError(string target, Exception ex)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Win10SearchBox");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "error.log"), DateTime.Now.ToString("s") + " " + target + " : " + ex.Message + "\r\n");
            }
            catch { }
        }

        public static List<ResultItem> DebugGetApps()
        {
            return GetApps();
        }
    }
}
