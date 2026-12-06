using System;
using System.Drawing;
using System.IO;
using FtpJumperLite.Models;
using FtpJumperLite.Ui;
using Xunit;

namespace FtpJumperLite.Tests
{
    /// <summary>
    /// 启动位置计算（纯函数）：center / remember / manual 三种模式，以及各种"窗口跑到屏幕外"的兜底。
    /// 坐标系：settings.json 里是逻辑像素，Compute 负责乘 DPI 换成物理像素。
    /// </summary>
    public sealed class WindowPlacementTests
    {
        // 主屏 + 左侧副屏（副屏在主屏左边时 X 为负，是真实可见的配置）
        private static readonly Rectangle Primary = new Rectangle(0, 0, 1920, 1040);
        private static readonly Rectangle LeftScreen = new Rectangle(-1280, 0, 1280, 1024);
        private static readonly Rectangle[] Screens = { Primary, LeftScreen }; // 下标 0 = 主屏

        [Fact]
        public void Center_CentersWindowInPrimaryWorkArea()
        {
            var size = new Size(600, 800);
            var rect = WindowPlacement.Compute(null, 1F, size, Screens, 0);

            Assert.Equal(size, rect.Size);
            Assert.Equal((1920 - 600) / 2, rect.X);
            Assert.Equal((1040 - 800) / 2, rect.Y);
        }

        [Fact]
        public void Manual_UsesXYAndKeepsWindowOnThatScreen()
        {
            var options = new WindowOptions { Placement = WindowPlacement.Manual, X = 100, Y = 50 };
            var rect = WindowPlacement.Compute(options, 1F, new Size(600, 800), Screens, 0);

            Assert.Equal(new Point(100, 50), rect.Location);
            Assert.Equal(new Size(600, 800), rect.Size);
        }

        [Fact]
        public void Manual_OnSecondScreen_UsesThatScreenAndClampsToItsEdge()
        {
            // 副屏工作区是 (-1280,0)-(0,1024)：坐标落在副屏里时就用副屏，不去抢主屏。
            var inside = WindowPlacement.Compute(
                new WindowOptions { Placement = WindowPlacement.Manual, X = -1200, Y = 40 },
                1F,
                new Size(600, 800),
                Screens,
                0);
            Assert.Equal(new Point(-1200, 40), inside.Location);
            Assert.True(LeftScreen.Contains(inside), "窗口应当完整落在副屏工作区内：" + inside);

            // 贴到副屏右边缘（右边会越过 x=0）→ 夹回来，不能伸到主屏上。
            var clamped = WindowPlacement.Compute(
                new WindowOptions { Placement = WindowPlacement.Manual, X = -300, Y = 40 },
                1F,
                new Size(600, 800),
                Screens,
                0);
            Assert.Equal(LeftScreen.Right, clamped.Right);
            Assert.True(LeftScreen.Contains(clamped), "夹紧后仍应完整落在副屏：" + clamped);
        }

        [Fact]
        public void Remember_WithSize_AppliesLogicalSizeTimesDpi()
        {
            var options = new WindowOptions
            {
                Placement = WindowPlacement.Remember,
                X = 200,
                Y = 100,
                RememberSize = true,
                Width = 500,
                Height = 700
            };

            var rect = WindowPlacement.Compute(options, 1.75F, new Size(999, 999), Screens, 0);

            // 逻辑 500x700 → 物理 875x1225；高度超过主屏工作区(1040) → 会被夹到 1040
            Assert.Equal(875, rect.Width);
            Assert.Equal(Primary.Height, rect.Height);
            Assert.True(Primary.Contains(rect), "夹紧后必须完整落在主屏工作区内：" + rect);
        }

        [Fact]
        public void Remember_WithoutStoredPosition_FallsBackToCenter()
        {
            var options = new WindowOptions { Placement = WindowPlacement.Remember };
            var rect = WindowPlacement.Compute(options, 1F, new Size(400, 300), Screens, 0);

            Assert.Equal((1920 - 400) / 2, rect.X);
            Assert.Equal((1040 - 300) / 2, rect.Y);
        }

        [Fact]
        public void Manual_OffscreenPoint_IsClampedIntoNearestScreen()
        {
            // 坐标来自旧分辨率/已拔掉的显示器：必须夹回最近的一块屏，不能留在屏幕外
            var options = new WindowOptions { Placement = WindowPlacement.Manual, X = 9000, Y = 9000 };
            var rect = WindowPlacement.Compute(options, 1F, new Size(500, 400), Screens, 0);

            Assert.True(Primary.Contains(rect), "应当被夹回主屏：" + rect);
            Assert.Equal(Primary.Right, rect.Right);
            Assert.Equal(Primary.Bottom, rect.Bottom);
        }

        [Fact]
        public void WindowLargerThanWorkArea_ShrinksAndPinsToTopLeft()
        {
            var options = new WindowOptions { Placement = WindowPlacement.Manual, X = 500, Y = 500 };
            var rect = WindowPlacement.Compute(options, 1F, new Size(3000, 2000), Screens, 0);

            Assert.Equal(Primary.Size, rect.Size);
            Assert.Equal(Primary.Location, rect.Location);
        }

        [Fact]
        public void DpiScale_ConvertsManualCoordinates()
        {
            var options = new WindowOptions { Placement = WindowPlacement.Manual, X = 100, Y = 60 };
            var rect = WindowPlacement.Compute(options, 1.75F, new Size(400, 300), Screens, 0);

            Assert.Equal(175, rect.X);
            Assert.Equal(105, rect.Y);
        }

        [Fact]
        public void Settings_Normalize_CleansWindowSection()
        {
            var settings = new UiSettings
            {
                Window = new WindowOptions
                {
                    Placement = "somewhere",
                    Width = -5,
                    Height = 0,
                    RememberSize = false
                }
            };

            var notes = settings.Normalize();

            Assert.Equal(WindowPlacement.Center, settings.Window!.Placement);
            Assert.False(settings.Window.RememberSize);
            Assert.Null(settings.Window.Width);
            Assert.Null(settings.Window.Height);
            Assert.Contains("window.placement", notes);
        }

        [Fact]
        public void Settings_RoundTrip_KeepsWindowSection()
        {
            var settings = UiSettings.CreateDefault();
            settings.Window = new WindowOptions
            {
                Placement = WindowPlacement.Remember,
                X = 120,
                Y = 80,
                RememberSize = true,
                Width = 560,
                Height = 980
            };

            var json = Newtonsoft.Json.JsonConvert.SerializeObject(settings);
            var parsed = Newtonsoft.Json.JsonConvert.DeserializeObject<UiSettings>(json);

            Assert.NotNull(parsed);
            Assert.Equal(WindowPlacement.Remember, parsed!.Window!.Placement);
            Assert.Equal(120, parsed.Window.X);
            Assert.Equal(80, parsed.Window.Y);
            Assert.True(parsed.Window.RememberSize);
            Assert.Equal(560, parsed.Window.Width);
            Assert.Equal(980, parsed.Window.Height);
        }

        // ---------- 单实例（命名互斥量） ----------

        [Fact]
        public void SingleInstance_SameConfigPath_BlocksSecondAcquire()
        {
            var configPath = Path.Combine(Path.GetTempPath(), "ftp-single-" + Guid.NewGuid().ToString("N"), "subjects.json");

            var first = FtpJumperLite.Services.SingleInstance.TryAcquire(configPath, out var mutex);
            Assert.True(first);
            Assert.NotNull(mutex);

            try
            {
                // 同一份配置的第二个实例必须被挡住
                var second = FtpJumperLite.Services.SingleInstance.TryAcquire(configPath, out var secondMutex);
                Assert.False(second);
                Assert.Null(secondMutex);

                // 换一份配置（不同目录）应当允许
                var otherPath = Path.Combine(Path.GetTempPath(), "ftp-single-" + Guid.NewGuid().ToString("N"), "subjects.json");
                Assert.True(FtpJumperLite.Services.SingleInstance.TryAcquire(otherPath, out var otherMutex));
                otherMutex?.Dispose();
            }
            finally
            {
                mutex!.Dispose();
            }

            // 释放后可以再次拿到
            Assert.True(FtpJumperLite.Services.SingleInstance.TryAcquire(configPath, out var again));
            again?.Dispose();
        }

        [Fact]
        public void SingleInstance_MutexName_IsStableAndCaseInsensitive()
        {
            var a = FtpJumperLite.Services.SingleInstance.MutexName(@"C:\data\subjects.json");
            var b = FtpJumperLite.Services.SingleInstance.MutexName(@"c:\DATA\subjects.json");
            Assert.Equal(a, b);
            Assert.StartsWith(@"Local\RE-FTPJumperLite-", a);

            var other = FtpJumperLite.Services.SingleInstance.MutexName(@"C:\data2\subjects.json");
            Assert.NotEqual(a, other);
        }
    }
}
