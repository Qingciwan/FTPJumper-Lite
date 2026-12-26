using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using FtpJumperLite.Services;
using FtpJumperLite.Ui;
using Xunit;

namespace FtpJumperLite.Tests
{
    /// <summary>
    /// 主窗体毛玻璃（亚克力）相关：染色字节序、settings.json 的 acrylic 字段（默认关 / 往返）、
    /// 自绘科目列表的"透底"开关。真正的 DWM 合成效果只能在真实桌面上肉眼验证，这里测可离线判定的部分。
    /// </summary>
    public sealed class AcrylicTests : IDisposable
    {
        private readonly string _dir;

        public AcrylicTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "FtpJumperLiteTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_dir))
                {
                    Directory.Delete(_dir, true);
                }
            }
            catch
            {
                // 忽略清理失败。
            }
        }

        [Fact]
        public void ToGradientColor_PacksAlphaAndReversedChannels()
        {
            // ACCENT_POLICY.GradientColor 是 0xAABBGGRR：从 Color（R,G,B）拼进去时 R 放最低字节、B 放最高。
            var color = Color.FromArgb(0x20, 0x30, 0x40); // R=0x20, G=0x30, B=0x40

            Assert.Equal(unchecked((int)0xFF403020), AcrylicBackdrop.ToGradientColor(color, 0xFF));
            Assert.Equal(unchecked((int)0x80403020), AcrylicBackdrop.ToGradientColor(color, 0x80));
        }

        [Fact]
        public void SettingsStore_Acrylic_DefaultsFalseAndRoundTrips()
        {
            var path = Path.Combine(_dir, "settings.json");
            var store = new SettingsStore(path);

            // 老配置文件里没有 acrylic 这个键：默认关，不会突然把主窗体变透明。
            Assert.True(store.TryLoad(out var defaults, out var error), error);
            Assert.False(defaults.Acrylic);

            File.WriteAllText(path, "{\"version\":1,\"theme\":\"dark\",\"acrylic\":true}");
            Assert.True(store.TryLoad(out var loaded, out var loadError), loadError);
            Assert.True(loaded.Acrylic);
            Assert.Equal("dark", loaded.Theme);

            // 保存后再读回来仍然是开：设置窗口点「确定」不会把这个开关弄丢。
            Assert.True(store.TrySave(loaded, out var saveError), saveError);
            Assert.Contains("\"acrylic\": true", File.ReadAllText(path));
            Assert.True(store.TryLoad(out var again, out var againError), againError);
            Assert.True(again.Acrylic);

            // 写回 false 也照样保存（不会因为"和默认一样"就被忽略）。
            again.Acrylic = false;
            Assert.True(store.TrySave(again, out var saveError2), saveError2);
            Assert.True(store.TryLoad(out var third, out var thirdError), thirdError);
            Assert.False(third.Acrylic);
        }

        [Fact]
        public void TryApplyAndDisable_RejectZeroHandle()
        {
            Assert.False(AcrylicBackdrop.TryApply(IntPtr.Zero, Color.Black));
            Assert.False(AcrylicBackdrop.Disable(IntPtr.Zero));
        }

        [Fact]
        public void SubjectList_GlassBackdrop_SwitchesBackgroundAndFollowsPalette()
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using (var list = new SubjectListControl())
                    {
                        // 普通模式：纯色底（不透明）。
                        Assert.Equal(UiPalette.Light().FormBack.ToArgb(), list.BackColor.ToArgb());
                        Assert.False(list.GlassBackdrop);

                        // 毛玻璃模式：底色透明，让窗口背景的亚克力透出来。
                        list.GlassBackdrop = true;
                        Assert.Equal(Color.Transparent.ToArgb(), list.BackColor.ToArgb());

                        // 换主题/换调色板（MainForm 会给列表重新赋 Palette）时仍然保持透明，不会被改回纯色。
                        list.Palette = UiPalette.Dark();
                        Assert.Equal(Color.Transparent.ToArgb(), list.BackColor.ToArgb());

                        // 关掉毛玻璃：恢复当前调色板的 FormBack。
                        list.GlassBackdrop = false;
                        Assert.Equal(UiPalette.Dark().FormBack.ToArgb(), list.BackColor.ToArgb());

                        // 切换 Palette 时若仍在毛玻璃模式，也保持透明。
                        list.GlassBackdrop = true;
                        list.Palette = UiPalette.Light();
                        Assert.Equal(Color.Transparent.ToArgb(), list.BackColor.ToArgb());
                    }
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            Assert.Null(failure);
        }

        [Fact]
        public void Win11Button_GlassBackdrop_SwitchesBackgroundAndFollowsPalette()
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using (var button = new Win11Button())
                    {
                        Assert.False(button.GlassBackdrop);

                        // 毛玻璃模式：按钮底色透明（不再自己刷 FormBack），圆角外由父容器透出玻璃。
                        button.GlassBackdrop = true;
                        Assert.Equal(Color.Transparent.ToArgb(), button.BackColor.ToArgb());

                        // 换主题/换调色板（MainForm 会给按钮重新赋 Palette）时仍保持透明。
                        button.Palette = UiPalette.Dark();
                        Assert.Equal(Color.Transparent.ToArgb(), button.BackColor.ToArgb());

                        // 关掉毛玻璃：恢复当前调色板的 FormBack。
                        button.GlassBackdrop = false;
                        Assert.Equal(UiPalette.Dark().FormBack.ToArgb(), button.BackColor.ToArgb());

                        // 再次打开时照样透明。
                        button.GlassBackdrop = true;
                        Assert.Equal(Color.Transparent.ToArgb(), button.BackColor.ToArgb());
                    }
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            Assert.Null(failure);
        }

        [Fact]
        public void Win11Button_OnPaint_GlassBackdrop_LeavesCornerAlphaZero()
        {
            // 亚克力能否透出来，取决于缓冲里圆角外像素的 alpha：
            // 普通模式整个矩形都是不透明 FormBack（alpha 255）；
            // 毛玻璃模式圆角外必须保持 alpha=0（DWM 只在 alpha=0 的像素上显示亚克力），
            // 圆角里面仍是正常的不透明填充。
            // 用 DIB section（与 WinForms 双缓冲缓冲区的形式一致）检查 alpha 字节；GDI+ 的 Bitmap 会把
            // GetHdc 期间的 GDI 写入按 GDI+ 规则合并回来，不适合验证这一点。
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using (var button = new Win11Button())
                    {
                        const int width = 120;
                        const int height = 40;
                        button.Size = new Size(width, height);
                        button.Palette = UiPalette.Dark();
                        var onPaint = typeof(Win11Button).GetMethod(
                            "OnPaint",
                            BindingFlags.Instance | BindingFlags.NonPublic);
                        Assert.NotNull(onPaint);

                        var dc = CreateCompatibleDC(IntPtr.Zero);
                        Assert.NotEqual(IntPtr.Zero, dc);
                        var header = new BitmapInfoHeader
                        {
                            biSize = (uint)Marshal.SizeOf(typeof(BitmapInfoHeader)),
                            biWidth = width,
                            biHeight = -height, // 自顶向下，方便按行读
                            biPlanes = 1,
                            biBitCount = 32
                        };
                        IntPtr bits;
                        var dib = CreateDIBSection(dc, ref header, 0, out bits, IntPtr.Zero, 0);
                        Assert.NotEqual(IntPtr.Zero, dib);
                        Assert.NotEqual(IntPtr.Zero, bits);
                        var oldObject = SelectObject(dc, dib);
                        try
                        {
                            // 普通模式：整块不透明。
                            using (var g = Graphics.FromHdc(dc))
                            {
                                onPaint.Invoke(button, new object[] { new PaintEventArgs(g, new Rectangle(0, 0, width, height)) });
                            }

                            Assert.Equal(255, ReadAlpha(bits, width, 0, 0));

                            button.GlassBackdrop = true;
                            using (var g = Graphics.FromHdc(dc))
                            {
                                onPaint.Invoke(button, new object[] { new PaintEventArgs(g, new Rectangle(0, 0, width, height)) });
                            }

                            // 左上角在圆角路径之外：alpha 必须是 0（GDI+ 清底/父容器重绘会给 255，导致深色方块角）。
                            Assert.Equal(0, ReadAlpha(bits, width, 0, 0));
                            // 圆角内部是正常的不透明填充。
                            Assert.Equal(255, ReadAlpha(bits, width, 60, 20));
                            Assert.Equal(unchecked((int)0xFF000000) | (UiPalette.Dark().CardBack.R << 16)
                                         | (UiPalette.Dark().CardBack.G << 8) | UiPalette.Dark().CardBack.B,
                                Marshal.ReadInt32(bits, ((20 * width) + 60) * 4));
                        }
                        finally
                        {
                            SelectObject(dc, oldObject);
                            DeleteObject(dib);
                            DeleteDC(dc);
                        }
                    }
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            Assert.Null(failure);
        }

        private static int ReadAlpha(IntPtr bits, int width, int x, int y)
        {
            return (Marshal.ReadInt32(bits, ((y * width) + x) * 4) >> 24) & 0xFF;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfoHeader
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BitmapInfoHeader header, uint usage, out IntPtr bits, IntPtr section, uint offset);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr obj);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);
    }
}
