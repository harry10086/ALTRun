using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using ALTRun.Models;
using ALTRun.Services;
using WpfMessageBox = System.Windows.MessageBox;
using WpfOpenFileDialog = Microsoft.Win32.OpenFileDialog;
using WpfSaveFileDialog = Microsoft.Win32.SaveFileDialog;

namespace ALTRun.Views
{
    public partial class ManageWindow : Window
    {
        private ObservableCollection<ShortCutItem> _viewList = new();
        private ShortCutItem? _selectedItem;

        public ManageWindow(ShortCutItem? itemToEdit = null, bool addNew = false)
        {
            InitializeComponent();
            WindowHelper.FitToWorkArea(this);
            SourceInitialized += (s, e) => WindowHelper.FitToWorkArea(this);
            InitVersionInfo();
            InitHotKeyControls();
            var currentTheme = ThemeManager.GetTheme(App.Config.Settings.Theme, App.Config.Settings.DarkMode);
            ApplyTheme(currentTheme);

            Loaded += (s, e) =>
            {
                ManageWindow_Loaded(s, e);

                if (addNew)
                {
                    BtnAdd_Click(this, new RoutedEventArgs());
                }
                else if (itemToEdit != null)
                {
                    SelectAndFocusItem(itemToEdit);
                }
            };
        }

        public void SelectAndFocusItem(ShortCutItem item)
        {
            var match = App.Config.Settings.ShortCuts.FirstOrDefault(x => x == item ||
                (x.ShortCut == item.ShortCut && x.Name == item.Name && x.CommandLine == item.CommandLine));

            if (match != null)
            {
                TxtFilter.Text = string.Empty;
                RefreshGrid();
                ShortcutGrid.SelectedItem = match;
                ShortcutGrid.ScrollIntoView(match);
                _selectedItem = match;
                EditShortCut.Text = match.ShortCut;
                EditName.Text = match.Name;
                EditCommandLine.Text = match.CommandLine;
                EditShortCut.Focus();
                EditShortCut.SelectAll();
            }
        }

        private void InitVersionInfo()
        {
            try
            {
                var ver = typeof(ManageWindow).Assembly.GetName().Version;
                string verStr = ver != null ? $"v{ver.Major}.{ver.Minor}.{ver.Build}" : "v2.1.0";
                Title = $"ALTRun {verStr} - 快捷方式管理中心";
            }
            catch
            {
                Title = "ALTRun v2.1.0 - 快捷方式管理中心";
            }
        }

        private void ManageWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // 绑定主题下拉选项
            CmbThemes.ItemsSource = ThemeManager.Themes;
            var currentTheme = ThemeManager.GetTheme(App.Config.Settings.Theme, App.Config.Settings.DarkMode);
            CmbThemes.SelectedItem = ThemeManager.Themes.FirstOrDefault(x => x.Id == currentTheme.Id) ?? ThemeManager.Themes[0];
            ApplyTheme(currentTheme);

            LoadCurrentHotKey();
            RefreshGrid();
        }

        private void InitHotKeyControls()
        {
            // 初始化常用按键候选列表
            var keys = new List<string>();

            // 字母 A-Z
            for (char c = 'A'; c <= 'Z'; c++)
            {
                keys.Add(c.ToString());
            }

            // 特殊键
            keys.Add("Space");
            keys.Add("Tab");
            keys.Add("Return");
            keys.Add("OemTilde");

            // 数字 0-9
            for (int i = 0; i <= 9; i++)
            {
                keys.Add("D" + i);
            }

            // 功能键 F1-F12
            for (int i = 1; i <= 12; i++)
            {
                keys.Add("F" + i);
            }

            CmbKey.ItemsSource = keys;
        }

        private void LoadCurrentHotKey()
        {
            string current = App.Config.Settings.HotKey;
            var (modifiers, key) = MainWindow.ParseHotKey(current);
            ChkAlt.IsChecked = (modifiers & KeyModifiers.Alt) != 0;
            ChkCtrl.IsChecked = (modifiers & KeyModifiers.Control) != 0;
            ChkShift.IsChecked = (modifiers & KeyModifiers.Shift) != 0;
            ChkWin.IsChecked = (modifiers & KeyModifiers.Windows) != 0;

            string keyStr = key == Key.Space ? "Space" : key.ToString();
            CmbKey.SelectedItem = keyStr;
            if (CmbKey.SelectedIndex < 0)
            {
                CmbKey.SelectedItem = "R";
            }
        }

        private void BtnSaveHotKey_Click(object sender, RoutedEventArgs e)
        {
            KeyModifiers modifiers = KeyModifiers.None;
            if (ChkAlt.IsChecked == true) modifiers |= KeyModifiers.Alt;
            if (ChkCtrl.IsChecked == true) modifiers |= KeyModifiers.Control;
            if (ChkShift.IsChecked == true) modifiers |= KeyModifiers.Shift;
            if (ChkWin.IsChecked == true) modifiers |= KeyModifiers.Windows;

            if (modifiers == KeyModifiers.None)
            {
                ModernDialog.ShowInfo(this, "提示", "请至少勾选一个修饰键（例如 Alt 或 Ctrl）！", "我知道了", ModernDialogIcon.Warning);
                return;
            }

            string? selectedKeyStr = CmbKey.SelectedItem as string;
            if (string.IsNullOrEmpty(selectedKeyStr))
            {
                ModernDialog.ShowInfo(this, "提示", "请选择主按键！", "我知道了", ModernDialogIcon.Warning);
                return;
            }

            Key key;
            if (selectedKeyStr == "Space")
            {
                key = Key.Space;
            }
            else if (!Enum.TryParse(selectedKeyStr, true, out key))
            {
                key = Key.R;
            }

            if (System.Windows.Application.Current.MainWindow is MainWindow mainWin)
            {
                bool success = mainWin.UpdateHotKey(modifiers, key);
                if (success)
                {
                    string hotkeyText = MainWindow.FormatHotKeyText(modifiers, key);
                    ModernDialog.ShowInfo(this, "设置成功", $"全局唤醒热键已成功更新为: {hotkeyText}", "确定", ModernDialogIcon.Success);
                }
                else
                {
                    ModernDialog.ShowInfo(this, "热键冲突", "热键注册失败！该按键组合可能已被系统或其他运行中的软件占用，请尝试其他组合（例如 Alt+Space 或 Ctrl+Shift+Space）。", "我知道了", ModernDialogIcon.Warning);
                }
            }
        }

        public void ApplyTheme(ThemeDefinition theme)
        {
            ThemeManager.ApplyTheme(this, theme);

            if (CmbThemes != null && (CmbThemes.SelectedItem as ThemeDefinition)?.Id != theme.Id)
            {
                var match = ThemeManager.Themes.FirstOrDefault(x => x.Id == theme.Id);
                if (match != null)
                {
                    CmbThemes.SelectedItem = match;
                }
            }

            // 表格行与边框特定对比配色
            if (theme.IsDark)
            {
                Resources["RowBg"] = new SolidColorBrush(theme.CardBgColor);
                Resources["RowAltBg"] = new SolidColorBrush(Color.FromRgb((byte)Math.Min(theme.CardBgColor.R + 6, 255),
                                                                         (byte)Math.Min(theme.CardBgColor.G + 6, 255),
                                                                         (byte)Math.Min(theme.CardBgColor.B + 8, 255)));
                Resources["RowHoverBg"] = new SolidColorBrush(theme.HoverBgColor);
                Resources["RowSelectedBg"] = new SolidColorBrush(theme.HighlightBgColor);
                Resources["HeaderBg"] = new SolidColorBrush(theme.BgColor);
                Resources["BtnBg"] = new SolidColorBrush(theme.CardBgColor);
                Resources["BtnFg"] = new SolidColorBrush(theme.TextColor);
                Resources["BtnBorder"] = new SolidColorBrush(theme.BorderColor);
                Resources["GridLine"] = new SolidColorBrush(Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF));
                Resources["BadgeBg"] = new SolidColorBrush(theme.BadgeBgColor);
            }
            else
            {
                Resources["RowBg"] = new SolidColorBrush(Colors.White);
                Resources["RowAltBg"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
                Resources["RowHoverBg"] = new SolidColorBrush(Color.FromRgb(0xEE, 0xF2, 0xF6));
                Resources["RowSelectedBg"] = new SolidColorBrush(theme.HighlightBgColor);
                Resources["HeaderBg"] = new SolidColorBrush(Color.FromRgb(0xEA, 0xED, 0xF4));
                Resources["BtnBg"] = new SolidColorBrush(Color.FromRgb(0xEE, 0xF0, 0xF4));
                Resources["BtnFg"] = new SolidColorBrush(theme.TextColor);
                Resources["BtnBorder"] = new SolidColorBrush(theme.BorderColor);
                Resources["GridLine"] = new SolidColorBrush(Color.FromArgb(0x18, 0x00, 0x00, 0x00));
                Resources["BadgeBg"] = new SolidColorBrush(theme.BadgeBgColor);
            }

            try
            {
                DwmHelper.ApplyModernWindowStyles(this, theme.IsDark);
            }
            catch { }
        }

        private void CmbThemes_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbThemes.SelectedItem is ThemeDefinition selected)
            {
                if (App.Config.Settings.Theme != selected.Id)
                {
                    App.Config.Settings.Theme = selected.Id;
                    App.Config.Settings.DarkMode = selected.IsDark;
                    App.Config.Save();

                    ApplyTheme(selected);

                    if (System.Windows.Application.Current.MainWindow is MainWindow mainWin)
                    {
                        mainWin.ApplyTheme(selected);
                    }
                }
            }
        }



        private void BtnToggleTheme_Click(object sender, RoutedEventArgs e)
        {
            var allThemes = ThemeManager.Themes;
            var current = ThemeManager.GetTheme(App.Config.Settings.Theme, App.Config.Settings.DarkMode);
            int idx = allThemes.FindIndex(x => x.Id == current.Id);
            int nextIdx = (idx + 1) % allThemes.Count;
            var nextTheme = allThemes[nextIdx];

            CmbThemes.SelectedItem = nextTheme;
        }

        private void RefreshGrid(string filter = "")
        {
            var source = App.Config.Settings.ShortCuts;
            if (!string.IsNullOrWhiteSpace(filter))
            {
                string lower = filter.ToLowerInvariant();
                source = source.Where(x => (x.ShortCut ?? "").ToLowerInvariant().Contains(lower) ||
                                           (x.Name ?? "").ToLowerInvariant().Contains(lower) ||
                                           (x.CommandLine ?? "").ToLowerInvariant().Contains(lower) ||
                                           (x.PinyinInitials ?? "").ToLowerInvariant().Contains(lower)).ToList();
            }

            _viewList = new ObservableCollection<ShortCutItem>(source);
            ShortcutGrid.ItemsSource = _viewList;
        }

        private void TxtFilter_TextChanged(object sender, TextChangedEventArgs e)
        {
            RefreshGrid(TxtFilter.Text);
        }

        private void ShortcutGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            int count = ShortcutGrid.SelectedItems.Count;
            TxtDelete.Text = count > 1 ? $"删除选中 ({count})" : "删除选中";

            if (count == 1 && ShortcutGrid.SelectedItem is ShortCutItem item)
            {
                _selectedItem = item;
                EditShortCut.Text = item.ShortCut;
                EditName.Text = item.Name;
                EditCommandLine.Text = item.CommandLine;
            }
            else if (count != 1)
            {
                _selectedItem = null;
            }
        }

        private void ShortcutGrid_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Delete && ShortcutGrid.SelectedItems.Count > 0)
            {
                BtnDelete_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
        }

        private void BtnBrowseFile_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new WpfOpenFileDialog
            {
                Title = "选择要启动的程序、快捷方式或文件",
                Filter = "所有支持的文件 (*.exe;*.lnk;*.bat;*.cmd;*.*)|*.exe;*.lnk;*.bat;*.cmd;*.*|应用程序 (*.exe)|*.exe|桌面快捷方式 (*.lnk)|*.lnk|批处理脚本 (*.bat;*.cmd)|*.bat;*.cmd|所有文件 (*.*)|*.*"
            };

            if (dialog.ShowDialog() == true)
            {
                string filePath = dialog.FileName;
                EditCommandLine.Text = filePath;

                // 若名称为空或是默认占位符，自动提取文件名
                if (string.IsNullOrWhiteSpace(EditName.Text) || EditName.Text == "新快捷方式")
                {
                    string name = Path.GetFileNameWithoutExtension(filePath);
                    EditName.Text = name;

                    if (string.IsNullOrWhiteSpace(EditShortCut.Text) || EditShortCut.Text == "new")
                    {
                        string initials = PinyinHelper.GetInitials(name).ToLowerInvariant();
                        EditShortCut.Text = !string.IsNullOrEmpty(initials) ? initials : name.ToLowerInvariant();
                    }
                }
            }
        }

        private void BtnBrowseFolder_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = "选择要快速打开的文件夹目录"
            };

            if (dialog.ShowDialog(this) == true)
            {
                string folderPath = dialog.FolderName;
                EditCommandLine.Text = folderPath;

                if (string.IsNullOrWhiteSpace(EditName.Text) || EditName.Text == "新快捷方式")
                {
                    string name = Path.GetFileName(folderPath);
                    if (string.IsNullOrEmpty(name)) name = folderPath;
                    EditName.Text = name;

                    if (string.IsNullOrWhiteSpace(EditShortCut.Text) || EditShortCut.Text == "new")
                    {
                        string initials = PinyinHelper.GetInitials(name).ToLowerInvariant();
                        EditShortCut.Text = !string.IsNullOrEmpty(initials) ? initials : name.ToLowerInvariant();
                    }
                }
            }
        }

        private void BtnSaveEdit_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedItem != null)
            {
                _selectedItem.ShortCut = EditShortCut.Text.Trim();
                _selectedItem.Name = EditName.Text.Trim();
                _selectedItem.CommandLine = EditCommandLine.Text.Trim();
                try
                {
                    _selectedItem.PinyinInitials = PinyinHelper.GetInitials(_selectedItem.Name);
                    _selectedItem.PinyinShortcut = PinyinHelper.GetInitials(_selectedItem.ShortCut);
                }
                catch
                {
                    _selectedItem.PinyinInitials = _selectedItem.Name.ToLowerInvariant();
                    _selectedItem.PinyinShortcut = _selectedItem.ShortCut.ToLowerInvariant();
                }

                App.Config.Save();
                RefreshGrid(TxtFilter.Text);
                ModernDialog.ShowInfo(this, "保存成功", "快捷项修改已保存！", "确定", ModernDialogIcon.Success);
            }
            else
            {
                // 若没有选中项，直接作为新增项保存
                var newItem = new ShortCutItem
                {
                    ShortCut = EditShortCut.Text.Trim(),
                    Name = EditName.Text.Trim(),
                    CommandLine = EditCommandLine.Text.Trim(),
                    Freq = 10
                };
                if (!string.IsNullOrEmpty(newItem.ShortCut) || !string.IsNullOrEmpty(newItem.Name))
                {
                    newItem.PinyinInitials = PinyinHelper.GetInitials(newItem.Name);
                    newItem.PinyinShortcut = PinyinHelper.GetInitials(newItem.ShortCut);
                    App.Config.Settings.ShortCuts.Insert(0, newItem);
                    App.Config.Save();
                    RefreshGrid(TxtFilter.Text);
                    ShortcutGrid.SelectedItem = newItem;
                    ModernDialog.ShowInfo(this, "添加成功", "已新增快捷方式！", "确定", ModernDialogIcon.Success);
                }
            }
        }

        public void BtnAdd_Click_External()
        {
            BtnAdd_Click(this, new RoutedEventArgs());
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            var newItem = new ShortCutItem
            {
                ShortCut = "new",
                Name = "新快捷方式",
                CommandLine = "",
                Freq = 10
            };

            App.Config.Settings.ShortCuts.Insert(0, newItem);
            App.Config.RefreshPinyinCache();
            App.Config.Save();
            RefreshGrid(TxtFilter.Text);

            ShortcutGrid.SelectedItem = newItem;
            EditShortCut.Focus();
            EditShortCut.SelectAll();
        }

        private void BtnScanApps_Click(object sender, RoutedEventArgs e)
        {
            var scanWin = new ScanAppsWindow
            {
                Owner = this
            };

            if (scanWin.ShowDialog() == true)
            {
                RefreshGrid(TxtFilter.Text);
            }
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            var selectedItems = ShortcutGrid.SelectedItems.OfType<ShortCutItem>().ToList();
            if (selectedItems.Count == 0)
            {
                ModernDialog.ShowInfo(this, "提示", "请先在表格中选择要删除的快捷方式。\n支持按住 Ctrl 键点选多项、Shift 键连选或 Ctrl+A 全选。", "我知道了", ModernDialogIcon.Info);
                return;
            }

            string confirmMsg;
            if (selectedItems.Count == 1)
            {
                confirmMsg = $"确定要删除快捷项 [{selectedItems[0].Name}] 吗？";
            }
            else
            {
                var previewNames = string.Join("、", selectedItems.Take(5).Select(x => string.IsNullOrWhiteSpace(x.Name) ? x.ShortCut : x.Name));
                if (selectedItems.Count > 5)
                {
                    previewNames += " 等";
                }
                confirmMsg = $"确定要批量删除选中的 {selectedItems.Count} 个快捷方式吗？\n\n包含：{previewNames}\n此操作不可恢复。";
            }

            if (ModernDialog.ShowConfirm(this, "确认删除", confirmMsg, "确认删除", "取消", ModernDialogIcon.Question))
            {
                foreach (var item in selectedItems)
                {
                    App.Config.Settings.ShortCuts.Remove(item);
                }

                _selectedItem = null;
                EditShortCut.Text = string.Empty;
                EditName.Text = string.Empty;
                EditCommandLine.Text = string.Empty;

                App.Config.Save();
                RefreshGrid(TxtFilter.Text);
            }
        }

        private void BtnImport_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new WpfOpenFileDialog
            {
                Filter = "ALTRun 列表文件 (ShortCutList.txt;FavoriteList.txt;*.txt;*.ini)|ShortCutList.txt;FavoriteList.txt;*.txt;*.ini|文本文件 (*.txt)|*.txt|INI 配置文件 (*.ini)|*.ini|所有文件 (*.*)|*.*",
                Title = "选择原版 ShortCutList.txt / FavoriteList.txt / INI 文件"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    var imported = App.Config.ImportFromLegacyFile(dialog.FileName);
                    if (imported.Count > 0)
                    {
                        foreach (var newItem in imported)
                        {
                            var existing = App.Config.Settings.ShortCuts.FirstOrDefault(x =>
                                x.ShortCut.Equals(newItem.ShortCut, StringComparison.OrdinalIgnoreCase) &&
                                x.Name.Equals(newItem.Name, StringComparison.OrdinalIgnoreCase));

                            if (existing != null)
                            {
                                existing.CommandLine = newItem.CommandLine;
                                existing.Freq = Math.Max(existing.Freq, newItem.Freq);
                            }
                            else
                            {
                                App.Config.Settings.ShortCuts.Add(newItem);
                            }
                        }

                        App.Config.RefreshPinyinCache();
                        App.Config.Save();
                        RefreshGrid(TxtFilter.Text);

                        ModernDialog.ShowInfo(this, "导入完成", $"成功解析并导入/更新了 {imported.Count} 个快捷方式！", "确定", ModernDialogIcon.Success);
                    }
                    else
                    {
                        ModernDialog.ShowInfo(this, "提示", "未能从文件中解析出有效的快捷方式项，请确保文件包含有效内容。", "我知道了", ModernDialogIcon.Warning);
                    }
                }
                catch (Exception ex)
                {
                    ModernDialog.ShowInfo(this, "错误", $"导入失败: {ex.Message}", "我知道了", ModernDialogIcon.Warning);
                }
            }
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new WpfSaveFileDialog
            {
                Filter = "ALTRun 列表文件 (*.txt)|*.txt|INI 配置文件 (*.ini)|*.ini",
                FileName = "ShortCutList.txt",
                Title = "导出为原版 ShortCutList.txt"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    App.Config.ExportToLegacyFile(dialog.FileName);
                    ModernDialog.ShowInfo(this, "导出完成", $"已成功导出到:\n{dialog.FileName}", "确定", ModernDialogIcon.Success);
                }
                catch (Exception ex)
                {
                    ModernDialog.ShowInfo(this, "错误", $"导出失败: {ex.Message}", "我知道了", ModernDialogIcon.Warning);
                }
            }
        }

        private async void BtnCheckUpdate_Click(object sender, RoutedEventArgs e)
        {
            var btn = BtnCheckUpdate;
            string originalText = TxtCheckUpdate.Text;
            btn.IsEnabled = false;
            TxtCheckUpdate.Text = "检查中...";

            try
            {
                var info = await UpdateCheckerService.CheckForUpdatesAsync();

                if (info.HasUpdate)
                {
                    string msg = $"当前版本: {info.CurrentVersion}\n" +
                                 $"最新版本: {info.LatestVersion}\n\n" +
                                 $"发现新版本，是否立即前往 GitHub 页面查看更新日志并下载安装？";

                    if (ModernDialog.ShowConfirm(this, "发现新版本", msg, "立即前往", "暂不", ModernDialogIcon.Update))
                    {
                        UpdateCheckerService.OpenUrl(info.ReleaseUrl);
                    }
                }
                else
                {
                    string statusDesc = string.IsNullOrEmpty(info.ErrorMessage)
                        ? "您当前使用的是最新版本，暂无可用更新。"
                        : $"检查更新出现提示: {info.ErrorMessage}";

                    string msg = $"当前运行版本: {info.CurrentVersion}\n" +
                                 $"GitHub 开源库: {UpdateCheckerService.RepoUrl}\n\n" +
                                 $"{statusDesc}\n\n" +
                                 $"是否打开 GitHub 仓库项目主页？";

                    if (ModernDialog.ShowConfirm(this, "ALTRun 版本与更新", msg, "打开主页", "关闭", ModernDialogIcon.Info))
                    {
                        UpdateCheckerService.OpenUrl(UpdateCheckerService.RepoUrl);
                    }
                }
            }
            catch (Exception ex)
            {
                ModernDialog.ShowInfo(this, "提示", $"检查更新出错: {ex.Message}", "我知道了", ModernDialogIcon.Warning);
            }
            finally
            {
                btn.IsEnabled = true;
                TxtCheckUpdate.Text = originalText;
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            MemoryOptimizer.TrimMemoryAsync(300);
        }
    }
}
