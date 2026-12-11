using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace AincradDesktop
{
    internal static class Taskbar
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Bounds { internal int Left, Top, Right, Bottom; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string name, string title);
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr handle, out Bounds rect);

        internal static Rect Lane(IntPtr pet, Matrix fromDevice)
        {
            var screen = Forms.Screen.FromHandle(pet);
            Rect nearest = Rect.Empty;
            double distance = double.MaxValue;
            foreach (string name in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            {
                IntPtr bar = IntPtr.Zero;
                while ((bar = FindWindowEx(IntPtr.Zero, bar, name, null)) != IntPtr.Zero)
                {
                    Bounds bounds;
                    if (!GetWindowRect(bar, out bounds)) continue;
                    var monitor = Forms.Screen.FromHandle(bar);
                    var full = monitor.Bounds;
                    var work = monitor.WorkingArea;
                    // Even with auto-hide, the exposed rail or work-area boundary is the floor.
                    if (bounds.Right - bounds.Left < full.Width / 2 || bounds.Top < full.Top + full.Height / 2)
                        continue;
                    int bottom = Math.Min(work.Bottom, Math.Min(full.Bottom, bounds.Top));
                    if (bottom <= work.Top) continue;
                    Rect lane = Rect.Transform(new Rect(work.Left, work.Top, work.Width, bottom - work.Top), fromDevice);
                    if (monitor.DeviceName == screen.DeviceName) return lane;
                    // A monitor without its own taskbar uses the nearest available rail.
                    double dx = (double)full.Left + full.Width / 2.0 - screen.Bounds.Left - screen.Bounds.Width / 2.0;
                    double dy = (double)full.Top + full.Height / 2.0 - screen.Bounds.Top - screen.Bounds.Height / 2.0;
                    if (dx * dx + dy * dy < distance) { distance = dx * dx + dy * dy; nearest = lane; }
                }
            }
            if (!nearest.IsEmpty) return nearest;
            var area = screen.WorkingArea;
            return Rect.Transform(new Rect(area.Left, area.Top, area.Width, area.Height), fromDevice);
        }
    }
}
