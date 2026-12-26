using System;
using System.Drawing;
using System.IO;
using System.Threading;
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
    }
}
