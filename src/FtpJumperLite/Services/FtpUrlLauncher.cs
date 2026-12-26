using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FtpJumperLite.Services
{
    /// <summary>
    /// 打开 FTP 网址（lite 版的核心）：**写死用文件资源管理器打开**。
    ///
    /// 为什么不能交给系统关联：ftp 是 URL 协议关联
    /// （<c>HKCU\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\ftp</c>），
    /// 教室一体机上常被第三方浏览器（经实测例如 360 浏览器）抢走，体验很差；
    /// 所以让资源管理器自己的 FTP 命名空间来打开。
    ///
    /// 打开方式（按顺序）：
    /// 1) **复用已有的资源管理器窗口**：用 Shell.Application (ShellWindows) 找到我们自己的 FTP 窗口
    ///    （LocationURL 以 ftp: 开头；优先上次用过的那个 HWND），调它的 Navigate(url) ——
    ///    同一个窗口换个地址，不再每点一个科目就多出一个资源管理器窗口；
    /// 2) 没有可复用的窗口 → 照旧 `explorer.exe "ftp://…"` 新开一个窗口（会在运行中的 explorer 里出现）；
    /// 3) 都失败 → ShellExecute(网址) → 只给出可手动粘贴的脱敏网址。
    ///
    /// 注意：进程拉起/导航调用成功只代表“已交给资源管理器”，对方是否连上远端要等窗口里出现内容；
    /// 日志只记录脱敏网址。
    /// </summary>
    public static class FtpUrlLauncher
    {
        /// <summary>最近一次用来打开 FTP 的资源管理器窗口句柄（下次优先复用它）。</summary>
        private static IntPtr _lastFtpWindow;

        /// <summary>
        /// 用文件资源管理器打开网址。成功返回 true；<paramref name="error"/> 为中文错误说明。
        /// <paramref name="maskedUrlForLog"/> 仅用于日志/提示，绝不要传入含明文密码的网址。
        /// </summary>
        public static bool TryOpen(string url, string maskedUrlForLog, out string error)
        {
            error = "";
            if (string.IsNullOrWhiteSpace(url))
            {
                error = "网址为空。";
                return false;
            }

            // 1) 首选：复用**已有**的资源管理器窗口（Navigate 到新网址）—— 同一个窗口换个位置，
            //    不再每点一个科目就多出一个资源管理器窗口。
            var reuseNote = "";
            if (TryNavigateReusableWindow(url, out reuseNote))
            {
                AppLogger.Info("已在已有的资源管理器窗口里打开 FTP 网址（未新开窗口）：" + maskedUrlForLog);
                return true;
            }

            if (reuseNote.Length > 0)
            {
                AppLogger.Info("没有可复用的资源管理器窗口（" + reuseNote + "），改为新开一个。");
            }

            // 2) 还没有可复用的窗口：照旧把网址交给 explorer.exe 新开一个窗口（绕开系统 ftp 关联）。
            var explorerError = "";
            if (ShellLauncher.TryOpenWith("explorer.exe", "\"" + url + "\"", out explorerError))
            {
                AppLogger.Info("已用文件资源管理器打开 FTP 网址（新窗口）：" + maskedUrlForLog);
                return true;
            }

            AppLogger.Warn("explorer.exe 启动失败（" + explorerError + "），改用系统默认处理器兜底：" + maskedUrlForLog);

            // 3) 兜底：系统默认的 ftp 处理器（可能是浏览器，总比什么都不开好）。
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                };
                using (Process.Start(psi))
                {
                }

                AppLogger.Info("已退回系统默认处理器打开 FTP 网址：" + maskedUrlForLog);
                return true;
            }
            catch (Exception ex)
            {
                // 4) 都失败：把脱敏网址交给老师手动粘贴。
                error = "无法用文件资源管理器打开该 FTP 网址。\r\n"
                        + "explorer.exe：" + explorerError + "\r\n"
                        + "系统默认处理器：" + ex.Message + "\r\n\r\n"
                        + "可手动把下面这行粘进资源管理器地址栏：\r\n" + maskedUrlForLog;
                AppLogger.Error("打开 FTP 网址失败：" + ex.GetType().Name + " - " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 这个位置是不是"我们自己的 FTP 窗口"（可以拿来导航）。
        /// 只认 ftp: 开头的地址：用户把窗口导航到本地文件夹/网站之后就不再拿它来用了。
        /// </summary>
        public static bool IsReusableFtpLocation(string? locationUrl)
        {
            if (string.IsNullOrWhiteSpace(locationUrl))
            {
                return false;
            }

            return locationUrl!.Trim().StartsWith("ftp:", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 找已有的 FTP 资源管理器窗口并 Navigate 到新网址。找不到/COM 不可用返回 false（note 说明原因）。
        /// 全部包在 try/catch 里：任何失败都只是退回"新开一个窗口"的老办法。
        /// </summary>
        private static bool TryNavigateReusableWindow(string url, out string note)
        {
            note = "";
            try
            {
                var shellType = Type.GetTypeFromProgID("Shell.Application");
                if (shellType == null)
                {
                    note = "Shell.Application COM 不可用";
                    return false;
                }

                dynamic shell = Activator.CreateInstance(shellType);
                dynamic windows = shell.Windows(); // IShellWindows：所有资源管理器窗口
                var count = Convert.ToInt32(windows.Count);

                object? chosen = null;
                var ftpWindows = 0;

                // 用 Count/Item 下标遍历（COM 集合的枚举器不如直接下标稳）。
                for (var i = 0; i < count; i++)
                {
                    try
                    {
                        dynamic window = windows.Item(i);
                        var location = (window.LocationURL as string) ?? "";
                        if (!IsReusableFtpLocation(location))
                        {
                            continue;
                        }

                        ftpWindows++;
                        var hwnd = new IntPtr(Convert.ToInt64(window.HWND));
                        if (hwnd == _lastFtpWindow)
                        {
                            chosen = window;
                            break;
                        }

                        if (chosen == null)
                        {
                            chosen = window;
                        }
                    }
                    catch
                    {
                        // 某个窗口读不到属性（例如桌面窗口）→ 跳过它。
                    }
                }

                if (chosen == null)
                {
                    note = "没有可复用的 FTP 窗口（共 " + count + " 个窗口，" + ftpWindows + " 个 FTP）";
                    return false;
                }

                dynamic target = chosen;
                target.Navigate(url);
                try
                {
                    _lastFtpWindow = new IntPtr(Convert.ToInt64(target.HWND));
                }
                catch
                {
                    // 记不住句柄不影响本次导航。
                }

                try
                {
                    target.Visible = true;
                    SetForegroundWindow(_lastFtpWindow);
                }
                catch
                {
                    // 提到前台失败也不影响导航本身。
                }

                return true;
            }
            catch (Exception ex)
            {
                note = ex.GetType().Name + "：" + ex.Message;
                return false;
            }
        }

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
    }
}
