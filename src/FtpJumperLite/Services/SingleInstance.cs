using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace FtpJumperLite.Services
{
    /// <summary>
    /// 单实例 + 激活已有窗口。
    /// 作用域：**按数据目录**（同一份 settings.json/subjects.json 只允许一个窗口，
    /// 这样"一堆进程往一个日志里塞东西"的问题就没了；不同 --cfg 仍可各开一个，方便调试）。
    /// 注意：--selfcheck / --url 这两种命令行模式不经过这里，任何时候都能跑。
    /// </summary>
    public static class SingleInstance
    {
        private const int SW_RESTORE = 9;

        /// <summary>
        /// 尝试拿到"本数据目录"的单实例锁。
        /// 拿到 → 返回 true 并带出 mutex（调用方用 using 释放）；
        /// 已被别的进程占用 → 返回 false，且 mutex 为 null。
        /// 出错（例如权限问题）时按"允许启动"处理，宁可多开也不能让程序起不来。
        /// </summary>
        public static bool TryAcquire(string? configPath, out Mutex? mutex)
        {
            mutex = null;
            try
            {
                var name = MutexName(configPath);
                var candidate = new Mutex(true, name, out var createdNew);
                if (!createdNew)
                {
                    candidate.Dispose();
                    return false;
                }

                mutex = candidate;
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Warn("单实例检查失败（按允许多开处理）：" + ex.Message);
                return true;
            }
        }

        /// <summary>互斥量名字：Local\ + 数据目录的哈希（路径不区分大小写）。</summary>
        public static string MutexName(string? configPath)
        {
            var full = NormalizeConfigPath(configPath);
            using (var sha1 = SHA1.Create())
            {
                var bytes = sha1.ComputeHash(Encoding.UTF8.GetBytes(full));
                var hex = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes)
                {
                    hex.Append(b.ToString("x2"));
                }

                return @"Local\RE-FTPJumperLite-" + hex.ToString(0, 16);
            }
        }

        /// <summary>
        /// 把已有主窗口提到前台。返回它的进程 ID；找不到窗口返回 0。
        /// 窗口标题必须与 MainForm 一致（由调用方传入，避免两处各写一份）。
        /// </summary>
        public static int ActivateExisting(string windowTitle)
        {
            try
            {
                var hwnd = FindWindow(null, windowTitle);
                if (hwnd == IntPtr.Zero)
                {
                    return 0;
                }

                GetWindowThreadProcessId(hwnd, out var pid);
                if (IsIconic(hwnd))
                {
                    ShowWindow(hwnd, SW_RESTORE);
                }

                SetForegroundWindow(hwnd);
                return (int)pid;
            }
            catch (Exception ex)
            {
                AppLogger.Warn("激活已有窗口失败：" + ex.Message);
                return 0;
            }
        }

        private static string NormalizeConfigPath(string? configPath)
        {
            var path = string.IsNullOrWhiteSpace(configPath) ? "default" : configPath!.Trim();
            try
            {
                path = Path.GetFullPath(path);
            }
            catch
            {
                // 非法路径就按原样比较。
            }

            return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToLowerInvariant();
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string? className, string? windowName);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hwnd, int command);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);
    }
}
