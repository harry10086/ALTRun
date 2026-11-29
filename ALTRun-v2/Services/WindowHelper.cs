using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace ALTRun.Services
{
    public static class WindowHelper
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        public static void FitToWorkArea(Window window, double margin = 16)
        {
            Rect workArea;
            try
            {
                var helper = new WindowInteropHelper(window);
                IntPtr hwnd = helper.Handle;

                if (hwnd != IntPtr.Zero)
                {
                    IntPtr hMonitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                    var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                    if (GetMonitorInfo(hMonitor, ref mi))
                    {
                        var source = PresentationSource.FromVisual(window);
                        double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
                        double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

                        workArea = new Rect(
                            mi.rcWork.Left / dpiX,
                            mi.rcWork.Top / dpiY,
                            (mi.rcWork.Right - mi.rcWork.Left) / dpiX,
                            (mi.rcWork.Bottom - mi.rcWork.Top) / dpiY);
                    }
                    else
                    {
                        workArea = SystemParameters.WorkArea;
                    }
                }
                else
                {
                    workArea = SystemParameters.WorkArea;
                }
            }
            catch
            {
                workArea = SystemParameters.WorkArea;
            }

            double maxW = Math.Max(400, workArea.Width - margin * 2);
            double maxH = Math.Max(300, workArea.Height - margin * 2);

            window.MaxWidth = maxW;
            window.MaxHeight = maxH;

            if (window.MinWidth > maxW) window.MinWidth = maxW;
            if (window.MinHeight > maxH) window.MinHeight = maxH;

            if (window.Width > maxW) window.Width = maxW;
            if (window.Height > maxH) window.Height = maxH;

            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = workArea.Left + Math.Max(margin, (workArea.Width - window.Width) / 2);
            window.Top = workArea.Top + Math.Max(margin, (workArea.Height - window.Height) / 2);
        }
    }
}
