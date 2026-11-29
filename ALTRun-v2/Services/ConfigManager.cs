using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using ALTRun.Models;

namespace ALTRun.Services
{
    public class AppSettings
    {
        public string HotKey { get; set; } = "Alt + R";
        public bool AutoRun { get; set; } = true;
        public string Theme { get; set; } = "obsidian";
        public bool DarkMode { get; set; } = true;
        public double WindowWidth { get; set; } = 660;
        public double WindowHeight { get; set; } = 460;
        public bool SingleClickToRun { get; set; } = true;
        public bool EnableNumberKeyDirect { get; set; } = true;
        public bool HideWhenLostFocus { get; set; } = true;
        public bool RunAsAdminShortcut { get; set; } = true;
        public List<ShortCutItem> ShortCuts { get; set; } = new();
    }

    public class ConfigManager
    {
        private readonly string _appDir;
        private readonly string _jsonConfigPath;

        public AppSettings Settings { get; private set; } = new();
        public bool IsFirstRun { get; private set; } = false;

        public ConfigManager()
        {
            try
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            }
            catch { }

            _appDir = AppDomain.CurrentDomain.BaseDirectory;
            _jsonConfigPath = Path.Combine(_appDir, "ALTRun_Config.json");
        }

        public static Encoding DetectLegacyEncoding(string path)
        {
            try
            {
                if (!File.Exists(path)) return Encoding.UTF8;
                long len = new FileInfo(path).Length;
                byte[] buffer = new byte[Math.Min(len, 4096)];
                if (buffer.Length == 0) return Encoding.UTF8;

                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    fs.Read(buffer, 0, buffer.Length);
                }

                // 1. 检查常见 BOM 签名
                if (buffer.Length >= 3 && buffer[0] == 0xEF && buffer[1] == 0xBB && buffer[2] == 0xBF)
                    return Encoding.UTF8;
                if (buffer.Length >= 2 && buffer[0] == 0xFF && buffer[1] == 0xFE)
                    return Encoding.Unicode;
                if (buffer.Length >= 2 && buffer[0] == 0xFE && buffer[1] == 0xFF)
                    return Encoding.BigEndianUnicode;

                // 2. 尝试使用严格 UTF-8 校验，遇到非法多字节序列抛出异常判定为 GBK
                var utf8Strict = new UTF8Encoding(false, throwOnInvalidBytes: true);
                try
                {
                    utf8Strict.GetString(buffer);
                    return Encoding.UTF8;
                }
                catch (DecoderFallbackException)
                {
                    try
                    {
                        return Encoding.GetEncoding("GB18030");
                    }
                    catch
                    {
                        return Encoding.GetEncoding(936);
                    }
                }
            }
            catch
            {
                return Encoding.UTF8;
            }
        }

        public void Load()
        {
            // 1. 如果存在现代 JSON 配置，优先读取（支持微小重试，防止开机瞬间文件被杀软或网盘同步锁定）
            if (File.Exists(_jsonConfigPath))
            {
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    try
                    {
                        using var fs = new FileStream(_jsonConfigPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                        using var reader = new StreamReader(fs, Encoding.UTF8);
                        string json = reader.ReadToEnd();

                        if (!string.IsNullOrWhiteSpace(json))
                        {
                            var settings = JsonSerializer.Deserialize<AppSettings>(json);
                            if (settings != null && settings.ShortCuts.Count > 0)
                            {
                                if (string.IsNullOrEmpty(settings.Theme))
                                {
                                    settings.Theme = settings.DarkMode ? "obsidian" : "pearl";
                                }
                                Settings = settings;

                                // 确保系统级现代快捷方式开箱即用，无感修复历史遗留失效配置
                                EnsureSystemShortcuts(Settings.ShortCuts);

                                RefreshPinyinCache();
                                Save();
                                return;
                            }
                        }
                        break;
                    }
                    catch (IOException)
                    {
                        System.Threading.Thread.Sleep(50);
                    }
                    catch { break; }
                }

                // 关键防护：只要磁盘上已存在配置文件（非空），即使由于某种原因解析异常，也绝对不判定为首次运行
                try
                {
                    var fileInfo = new FileInfo(_jsonConfigPath);
                    if (fileInfo.Exists && fileInfo.Length > 0)
                    {
                        IsFirstRun = false;
                    }
                }
                catch { }
            }

            // 2. 自动检测旧版原版 ShortCutList.txt 或 ShortCut.ini
            string[] possiblePaths = new[]
            {
                Path.Combine(_appDir, "ShortCutList.txt"),
                Path.Combine(Directory.GetParent(_appDir)?.FullName ?? _appDir, "ShortCutList.txt"),
                Path.Combine(_appDir, "ShortCut.ini"),
                Path.Combine(Directory.GetParent(_appDir)?.FullName ?? _appDir, "ShortCut.ini")
            };

            foreach (var path in possiblePaths)
            {
                if (File.Exists(path))
                {
                    var imported = ImportFromLegacyFile(path);
                    if (imported.Count > 0)
                    {
                        Settings.ShortCuts = imported;

                        // 尝试加载对应的 FavoriteList.txt
                        string favPath = Path.Combine(Path.GetDirectoryName(path) ?? "", "FavoriteList.txt");
                        ApplyFavoriteList(favPath);

                        // 确保系统快捷指令开箱可用
                        EnsureSystemShortcuts(Settings.ShortCuts);

                        RefreshPinyinCache();
                        Save();
                        return;
                    }
                }
            }

            // 3. 首次启动开箱即用：直接加载内置 Win10/11 现代快捷列表
            // 如果本地已有配置文件（例如虽然由于某种原因读取失败），决不能重置或标记为首次运行
            if (!File.Exists(_jsonConfigPath))
            {
                IsFirstRun = true;
            }
            Settings.ShortCuts = GenerateModernDefaultShortcuts();
            RefreshPinyinCache();
            Save();
        }

        public void Save()
        {
            try
            {
                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(Settings, options);
                File.WriteAllText(_jsonConfigPath, json, Encoding.UTF8);
            }
            catch { }
        }

        public void RefreshPinyinCache()
        {
            foreach (var item in Settings.ShortCuts)
            {
                try
                {
                    item.PinyinInitials = PinyinHelper.GetInitials(item.Name ?? "");
                    item.PinyinShortcut = PinyinHelper.GetInitials(item.ShortCut ?? "");
                }
                catch
                {
                    item.PinyinInitials = (item.Name ?? "").ToLowerInvariant();
                    item.PinyinShortcut = (item.ShortCut ?? "").ToLowerInvariant();
                }
            }
        }

        public List<ShortCutItem> ImportFromLegacyFile(string filePath)
        {
            var list = new List<ShortCutItem>();
            if (!File.Exists(filePath)) return list;

            try
            {
                var encoding = DetectLegacyEncoding(filePath);
                string[] lines = File.ReadAllLines(filePath, encoding);

                foreach (var rawLine in lines)
                {
                    string line = rawLine.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith("//") || line.StartsWith(";") || line.StartsWith("%"))
                        continue;

                    // 1. 尝试以管道符 '|' 切分
                    if (line.Contains('|'))
                    {
                        string[] parts = line.Split('|');
                        if (parts.Length >= 5)
                        {
                            var item = new ShortCutItem();
                            string freqStr = parts[0].Trim();
                            if (freqStr.StartsWith("F", StringComparison.OrdinalIgnoreCase))
                            {
                                freqStr = freqStr.Substring(1);
                            }
                            int.TryParse(freqStr, out int freq);
                            item.Freq = freq;

                            string paramTypeStr = parts[1].Trim();
                            if (Enum.TryParse<ParamType>(paramTypeStr, true, out var pt))
                            {
                                item.ParamType = pt;
                            }

                            item.ShortCut = parts[2].Trim();
                            item.Name = parts[3].Trim();
                            item.CommandLine = string.Join("|", parts.Skip(4)).Trim();

                            if (!string.IsNullOrEmpty(item.ShortCut) || !string.IsNullOrEmpty(item.Name))
                            {
                                list.Add(item);
                            }
                        }
                        else if (parts.Length == 4)
                        {
                            var item = new ShortCutItem
                            {
                                ShortCut = parts[1].Trim(),
                                Name = parts[2].Trim(),
                                CommandLine = parts[3].Trim()
                            };
                            if (!string.IsNullOrEmpty(item.ShortCut) || !string.IsNullOrEmpty(item.Name))
                            {
                                list.Add(item);
                            }
                        }
                        else if (parts.Length == 3)
                        {
                            var item = new ShortCutItem
                            {
                                ShortCut = parts[0].Trim(),
                                Name = parts[1].Trim(),
                                CommandLine = parts[2].Trim()
                            };
                            if (!string.IsNullOrEmpty(item.ShortCut) || !string.IsNullOrEmpty(item.Name))
                            {
                                list.Add(item);
                            }
                        }
                        else if (parts.Length == 2)
                        {
                            // 兼容 FavoriteList.txt 格式: Keyword|Name
                            string keyword = parts[0].Trim();
                            string name = parts[1].Trim();
                            var existing = Settings.ShortCuts.Find(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                                                                       x.ShortCut.Equals(keyword, StringComparison.OrdinalIgnoreCase));
                            if (existing != null)
                            {
                                existing.Freq += 500;
                            }
                            else
                            {
                                list.Add(new ShortCutItem
                                {
                                    ShortCut = keyword,
                                    Name = name,
                                    CommandLine = name,
                                    Freq = 500
                                });
                            }
                        }
                    }
                    // 2. 兼容早期以逗号 ',' 切分的老版本
                    else if (line.Contains(','))
                    {
                        string[] parts = line.Split(',');
                        if (parts.Length >= 3)
                        {
                            list.Add(new ShortCutItem
                            {
                                ShortCut = parts[0].Trim(),
                                Name = parts[1].Trim(),
                                CommandLine = string.Join(",", parts.Skip(2)).Trim()
                            });
                        }
                    }
                }

                // 若导入的是 ShortCutList.txt，同时自动检测同目录下是否存在 FavoriteList.txt 并融合加权
                string dir = Path.GetDirectoryName(filePath) ?? "";
                string favPath = Path.Combine(dir, "FavoriteList.txt");
                if (File.Exists(favPath))
                {
                    ApplyFavoriteList(favPath);
                }
            }
            catch { }

            return list;
        }

        private void ApplyFavoriteList(string favPath)
        {
            if (!File.Exists(favPath)) return;
            try
            {
                var encoding = DetectLegacyEncoding(favPath);
                var lines = File.ReadAllLines(favPath, encoding);
                foreach (var line in lines)
                {
                    var parts = line.Split('|');
                    if (parts.Length >= 2)
                    {
                        string keyword = parts[0].Trim();
                        string name = parts[1].Trim();

                        var match = Settings.ShortCuts.Find(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                                                                 x.ShortCut.Equals(keyword, StringComparison.OrdinalIgnoreCase));
                        if (match != null)
                        {
                            match.Freq += 500; // 最爱置顶加权
                        }
                    }
                }
            }
            catch { }
        }

        public void ExportToLegacyFile(string filePath)
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var item in Settings.ShortCuts)
                {
                    sb.AppendLine($"F{item.Freq,-8}|{item.ParamType,-20}|{item.ShortCut,-30}|{item.Name,-30}|{item.CommandLine}");
                }
                File.WriteAllText(filePath, sb.ToString(), Encoding.GetEncoding("GB18030"));
            }
            catch { }
        }

        public static void EnsureSystemShortcuts(List<ShortCutItem> shortcuts)
        {
            if (shortcuts == null) return;

            // 1. 自动将旧版已失效的 WinCtl / SetSuspendState 指令无感升级为现代原生协议
            foreach (var item in shortcuts)
            {
                if (string.IsNullOrWhiteSpace(item.CommandLine)) continue;
                string cmd = item.CommandLine.Trim();

                if (cmd.Contains("WinCtl", StringComparison.OrdinalIgnoreCase))
                {
                    string lower = cmd.ToLowerInvariant();
                    if (lower.Contains("minall"))
                        item.CommandLine = "win:desktop";
                    else if (lower.Contains("max all") || lower.Contains("maxall"))
                        item.CommandLine = "win:maxall";
                    else if (lower.Contains("close all") || lower.Contains("closeall"))
                        item.CommandLine = "win:closeall";
                    else if (lower.Contains("untop"))
                        item.CommandLine = "win:untop";
                    else if (lower.Contains("top"))
                        item.CommandLine = "win:top";
                    else if (lower.Contains("min"))
                        item.CommandLine = "win:min";
                    else if (lower.Contains("max"))
                        item.CommandLine = "win:max";
                    else if (lower.Contains("close"))
                        item.CommandLine = "win:close";
                }
                else if (cmd.Contains("SetSuspendState", StringComparison.OrdinalIgnoreCase) && cmd.Contains("powrprof.dll", StringComparison.OrdinalIgnoreCase))
                {
                    item.CommandLine = "sys:sleep";
                }
                else if (cmd.StartsWith("::{"))
                {
                    item.CommandLine = $"explorer.exe shell:{cmd}";
                }
            }

            // 2. 检查关键系统级快捷方式是否已存在，如缺失则自动智能补齐
            var essentials = GetEssentialSystemShortcuts();
            foreach (var def in essentials)
            {
                bool exists = shortcuts.Any(x =>
                    (x.ShortCut?.Equals(def.ShortCut, StringComparison.OrdinalIgnoreCase) == true) ||
                    (x.CommandLine?.Equals(def.CommandLine, StringComparison.OrdinalIgnoreCase) == true));

                if (!exists)
                {
                    shortcuts.Add(def);
                }
            }
        }

        public static List<ShortCutItem> GetEssentialSystemShortcuts()
        {
            return new List<ShortCutItem>
            {
                new() { ShortCut = "desktop", Name = "显示桌面", CommandLine = "win:desktop", Freq = 130 },
                new() { ShortCut = "top", Name = "置顶当前窗口", CommandLine = "win:top", Freq = 95 },
                new() { ShortCut = "untop", Name = "取消置顶当前窗口", CommandLine = "win:untop", Freq = 60 },
                new() { ShortCut = "minall", Name = "最小化所有窗口", CommandLine = "win:minall", Freq = 85 },
                new() { ShortCut = "maxall", Name = "还原所有窗口", CommandLine = "win:maxall", Freq = 75 },
                new() { ShortCut = "closewin", Name = "关闭当前窗口", CommandLine = "win:close", Freq = 65 },
                new() { ShortCut = "closeall", Name = "关闭全部普通窗口", CommandLine = "win:closeall", Freq = 50 },
                new() { ShortCut = "lock", Name = "锁定屏幕", CommandLine = "sys:lock", Freq = 90 },
                new() { ShortCut = "sleep", Name = "系统睡眠", CommandLine = "sys:sleep", Freq = 80 },
                new() { ShortCut = "r", Name = "运行 (直接回车打开运行框)", CommandLine = "{%p}", Freq = 85 }
            };
        }

        public static List<ShortCutItem> GenerateModernDefaultShortcuts()
        {
            return new List<ShortCutItem>
            {
                // ── 系统窗口与桌面管理 ──
                new() { ShortCut = "desktop", Name = "显示桌面", CommandLine = "win:desktop", Freq = 130 },
                new() { ShortCut = "top", Name = "置顶当前窗口", CommandLine = "win:top", Freq = 95 },
                new() { ShortCut = "untop", Name = "取消置顶当前窗口", CommandLine = "win:untop", Freq = 60 },
                new() { ShortCut = "minall", Name = "最小化所有窗口", CommandLine = "win:minall", Freq = 85 },
                new() { ShortCut = "maxall", Name = "还原所有窗口", CommandLine = "win:maxall", Freq = 75 },
                new() { ShortCut = "closewin", Name = "关闭当前窗口", CommandLine = "win:close", Freq = 65 },
                new() { ShortCut = "closeall", Name = "关闭全部普通窗口", CommandLine = "win:closeall", Freq = 50 },

                // ── 电源与系统安全 ──
                new() { ShortCut = "lock", Name = "锁定屏幕", CommandLine = "sys:lock", Freq = 90 },
                new() { ShortCut = "sleep", Name = "系统睡眠", CommandLine = "sys:sleep", Freq = 80 },
                new() { ShortCut = "shutdown", Name = "立即关机", CommandLine = "shutdown.exe /s /t 0", Freq = 50 },
                new() { ShortCut = "reboot", Name = "立即重启", CommandLine = "shutdown.exe /r /t 0", Freq = 50 },

                // ── 原生工具与常用终端 ──
                new() { ShortCut = "r", Name = "运行 (直接回车打开运行框)", CommandLine = "{%p}", Freq = 85 },
                new() { ShortCut = "wt", Name = "Windows Terminal 终端", CommandLine = "wt.exe", Freq = 120 },
                new() { ShortCut = "pwsh", Name = "PowerShell 终端", CommandLine = "powershell.exe", Freq = 90 },
                new() { ShortCut = "cmd", Name = "命令提示符", CommandLine = "cmd.exe", Freq = 80 },
                new() { ShortCut = "calc", Name = "计算器", CommandLine = "calc.exe", Freq = 100 },
                new() { ShortCut = "snip", Name = "截图工具 (剪切板)", CommandLine = "ms-screenclip:", Freq = 95 },
                new() { ShortCut = "task", Name = "任务管理器", CommandLine = "taskmgr.exe", Freq = 90 },
                new() { ShortCut = "pad", Name = "记事本", CommandLine = "notepad.exe", Freq = 75 },
                new() { ShortCut = "reg", Name = "注册表编辑器", CommandLine = "regedit.exe", Freq = 60 },
                new() { ShortCut = "dev", Name = "设备管理器", CommandLine = "devmgmt.msc", Freq = 55 },
                new() { ShortCut = "hosts", Name = "编辑 Hosts 文件", CommandLine = "notepad.exe C:\\Windows\\System32\\drivers\\etc\\hosts", Freq = 50 },

                // ── Windows 10/11 现代设置 ──
                new() { ShortCut = "set", Name = "Windows 设置主页", CommandLine = "ms-settings:", Freq = 90 },
                new() { ShortCut = "app", Name = "已安装应用 (卸载程序)", CommandLine = "ms-settings:appsfeatures", Freq = 80 },
                new() { ShortCut = "net", Name = "网络与 Internet 设置", CommandLine = "ms-settings:network", Freq = 70 },
                new() { ShortCut = "blue", Name = "蓝牙与设备设置", CommandLine = "ms-settings:bluetooth", Freq = 65 },
                new() { ShortCut = "up", Name = "Windows 更新检查", CommandLine = "ms-settings:windowsupdate", Freq = 60 },
                new() { ShortCut = "vol", Name = "声音与音量混合器", CommandLine = "ms-settings:sound", Freq = 55 },

                // ── 常用系统路径与控制面板 ──
                new() { ShortCut = "pc", Name = "此电脑", CommandLine = "explorer.exe shell:::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", Freq = 100 },
                new() { ShortCut = "down", Name = "下载文件夹", CommandLine = "shell:Downloads", Freq = 80 },
                new() { ShortCut = "startup", Name = "系统启动文件夹", CommandLine = "shell:startup", Freq = 60 },
                new() { ShortCut = "recent", Name = "最近打开文件", CommandLine = "shell:Recent", Freq = 55 },
                new() { ShortCut = "control", Name = "控制面板", CommandLine = "control.exe", Freq = 65 },
                new() { ShortCut = "sys", Name = "系统属性 (高级环境变量)", CommandLine = "Sysdm.cpl", Freq = 50 },

                // ── 网络搜索与剪贴板增强 ──
                new() { ShortCut = "g", Name = "Google 搜索", CommandLine = "https://www.google.com/search?q=%p", ParamType = ParamType.ptUTF8Query, Freq = 70 },
                new() { ShortCut = "b", Name = "百度搜索", CommandLine = "https://www.baidu.com/s?wd=%p", ParamType = ParamType.ptURLQuery, Freq = 60 },
                new() { ShortCut = "gh", Name = "GitHub 仓库搜索", CommandLine = "https://github.com/search?q=%p", ParamType = ParamType.ptUTF8Query, Freq = 50 },
                new() { ShortCut = "cg", Name = "Google 搜索剪贴板内容", CommandLine = "https://www.google.com/search?q={%c}", Freq = 40 },
                new() { ShortCut = "cb", Name = "百度搜索剪贴板内容", CommandLine = "https://www.baidu.com/s?wd={%c}", Freq = 40 }
            };
        }
    }
}
