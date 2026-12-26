using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FtpJumperLite.Ui
{
    /// <summary>
    /// 主窗体的"毛玻璃"（Windows 10 1803+ 的亚克力）：用 SetWindowCompositionAttribute 把窗口背景
    /// 换成 DWM 合成的"模糊 + 染色"层。Windows 10 上实测可用；远程桌面 / 系统过老 / 调用失败时
    /// 调用方保持纯色（<see cref="UnavailableReason"/> 给出原因，供日志使用）。
    /// 注意：这是未公开的 API，只在"用户明确在 settings.json 里打开了 acrylic"时才调用。
    /// </summary>
    public static class AcrylicBackdrop
    {
        private const int WcaAccentPolicy = 19;
        private const int AccentDisabled = 0;
        private const int AccentEnableAcrylicBlurBehind = 4;

        /// <summary>本机能不能用亚克力：null = 可以；否则返回原因（写日志 / 回退纯色）。</summary>
        public static string? UnavailableReason()
        {
            var version = Environment.OSVersion.Version;
            if (version.Major < 10 || version.Build < 17134)
            {
                return "系统早于 Windows 10 1803，没有亚克力";
            }

            if (SystemInformation.TerminalServerSession)
            {
                return "远程桌面会话里不启用亚克力";
            }

            try
            {
                if (DwmIsCompositionEnabled(out var enabled) != 0 || !enabled)
                {
                    return "DWM 窗口合成没有开启";
                }
            }
            catch
            {
                return "读不到 DWM 窗口合成状态";
            }

            return null;
        }

        /// <summary>
        /// 把窗口背景换成亚克力。<paramref name="tint"/> 是染色（一般用调色板的 formBack），
        /// <paramref name="alpha"/> 越高越接近 tint 本身（0xFF = 最深的玻璃；越低越亮、越"洗白"）。
        /// </summary>
        public static bool TryApply(IntPtr hwnd, Color tint, byte alpha = 0xFF)
        {
            if (hwnd == IntPtr.Zero || UnavailableReason() != null)
            {
                return false;
            }

            return SetAccentPolicy(hwnd, AccentEnableAcrylicBlurBehind, ToGradientColor(tint, alpha));
        }

        /// <summary>关掉亚克力，恢复普通的纯色窗口。</summary>
        public static bool Disable(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return false;
            }

            return SetAccentPolicy(hwnd, AccentDisabled, 0);
        }

        /// <summary>
        /// ACCENT_POLICY.GradientColor 的字节序是 0xAABBGGRR（跟 GDI 的 0x00RRGGBB 相反），
        /// 写错的话红蓝会互换 —— tint 用调色板的 formBack 时肉眼不太看得出来，但颜色就不准了。
        /// </summary>
        public static int ToGradientColor(Color tint, byte alpha)
        {
            return (alpha << 24) | (tint.B << 16) | (tint.G << 8) | tint.R;
        }

        private static bool SetAccentPolicy(IntPtr hwnd, int state, int gradientColor)
        {
            var accent = new AccentPolicy
            {
                AccentState = state,
                // 2 = 四边都画（Win10 上不加这个，有些版本只模糊客户区以外的部分）。
                AccentFlags = state == AccentDisabled ? 0 : 2,
                GradientColor = gradientColor,
                AnimationId = 0
            };

            var size = Marshal.SizeOf(typeof(AccentPolicy));
            var pointer = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, pointer, false);
                var data = new WindowCompositionAttributeData
                {
                    Attribute = WcaAccentPolicy,
                    Data = pointer,
                    Size = size
                };
                return SetWindowCompositionAttribute(hwnd, ref data);
            }
            catch
            {
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public int AccentState;
            public int AccentFlags;
            public int GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int Size;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmIsCompositionEnabled(out bool enabled);
    }
}
