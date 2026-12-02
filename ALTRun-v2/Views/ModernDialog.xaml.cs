using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ALTRun.Services;
using Color = System.Windows.Media.Color;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ALTRun.Views
{
    public enum ModernDialogIcon
    {
        Info,
        Update,
        Success,
        Warning,
        Question
    }

    public partial class ModernDialog : Window
    {
        private const string InfoPathData = "M11,9H13V7H11M12,20C7.59,20 4,16.41 4,12C4,7.59 7.59,4 12,4C16.41,4 20,7.59 20,12C20,16.41 16.41,20 12,20M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2M11,17H13V11H11V17Z";
        private const string UpdatePathData = "M17.65,6.35C16.2,4.9 14.21,4 12,4A8,8 0 0,0 4,12A8,8 0 0,0 12,20C15.73,20 18.84,17.45 19.73,14H17.65C16.83,16.33 14.61,18 12,18A6,6 0 0,1 6,12A6,6 0 0,1 12,6C13.66,6 15.14,6.69 16.22,7.78L13,11H20V4L17.65,6.35Z";
        private const string SuccessPathData = "M12,2A10,10 0 0,1 22,12A10,10 0 0,1 12,22A10,10 0 0,1 2,12A10,10 0 0,1 12,2M12,4A8,8 0 0,0 4,12A8,8 0 0,0 12,20A8,8 0 0,0 20,12A8,8 0 0,0 12,4M11,16.5L6.5,12L7.91,10.59L11,13.67L16.59,8.09L18,9.5L11,16.5Z";
        private const string WarningPathData = "M13,14H11V10H13M13,18H11V16H13M1,21H23L12,2L1,21Z";
        private const string QuestionPathData = "M15.07,11.25L14.17,12.17C13.45,12.89 13,13.5 13,15H11V14.5C11,13.39 11.45,12.39 12.17,11.67L13.41,10.41C13.78,10.05 14,9.55 14,9C14,7.89 13.1,7 12,7A2,2 0 0,0 10,9H8A4,4 0 0,1 12,5A4,4 0 0,1 16,9C16,9.88 15.64,10.67 15.07,11.25M13,19H11V17H13M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12C22,6.47 17.5,2 12,2Z";

        public ModernDialog(string title, string message, string primaryText, string? secondaryText, ModernDialogIcon icon)
        {
            InitializeComponent();

            try
            {
                var theme = ThemeManager.GetTheme(App.Config.Settings.Theme, App.Config.Settings.DarkMode);
                ThemeManager.ApplyTheme(this, theme);
            }
            catch { }

            TxtTitle.Text = title;
            TxtMessage.Text = message;
            BtnPrimary.Content = primaryText;

            if (string.IsNullOrEmpty(secondaryText))
            {
                BtnSecondary.Visibility = Visibility.Collapsed;
            }
            else
            {
                BtnSecondary.Content = secondaryText;
                BtnSecondary.Visibility = Visibility.Visible;
            }

            ConfigureIcon(icon);
            Loaded += (s, e) => BtnPrimary.Focus();
        }

        private void ConfigureIcon(ModernDialogIcon icon)
        {
            string data = icon switch
            {
                ModernDialogIcon.Update => UpdatePathData,
                ModernDialogIcon.Success => SuccessPathData,
                ModernDialogIcon.Warning => WarningPathData,
                ModernDialogIcon.Question => QuestionPathData,
                _ => InfoPathData
            };
            IconPath.Data = Geometry.Parse(data);

            if (icon == ModernDialogIcon.Warning)
            {
                IconPath.Fill = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                IconBadge.Background = new SolidColorBrush(Color.FromArgb(0x28, 0xF5, 0x9E, 0x0B));
            }
            else if (icon == ModernDialogIcon.Success)
            {
                IconPath.Fill = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81));
                IconBadge.Background = new SolidColorBrush(Color.FromArgb(0x28, 0x10, 0xB9, 0x81));
            }
        }

        public static void ShowInfo(Window? owner, string title, string message, string okText = "我知道了", ModernDialogIcon icon = ModernDialogIcon.Info)
        {
            var dlg = new ModernDialog(title, message, okText, null, icon);
            AttachOwner(dlg, owner);
            dlg.ShowDialog();
        }

        public static bool ShowConfirm(Window? owner, string title, string message, string yesText = "是", string noText = "否", ModernDialogIcon icon = ModernDialogIcon.Question)
        {
            var dlg = new ModernDialog(title, message, yesText, noText, icon);
            AttachOwner(dlg, owner);
            return dlg.ShowDialog() == true;
        }

        private static void AttachOwner(Window dlg, Window? owner)
        {
            if (owner != null && owner.IsVisible)
            {
                dlg.Owner = owner;
                dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
        }

        private void BtnPrimary_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }

        private void BtnSecondary_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void BtnCloseX_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
                Close();
                e.Handled = true;
            }
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject dep)
            {
                DependencyObject? cur = dep;
                while (cur != null)
                {
                    if (cur is System.Windows.Controls.Button)
                        return;
                    cur = VisualTreeHelper.GetParent(cur);
                }
            }

            if (e.LeftButton == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }
    }
}
