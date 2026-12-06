using System;
using System.Drawing;
using FtpJumperLite.Models;

namespace FtpJumperLite.Ui
{
    /// <summary>
    /// 算"启动时窗口该出现在哪、多大"。
    /// 纯逻辑（只吃矩形、不碰窗体/屏幕枚举），方便做回归测试。
    /// 坐标与尺寸在 settings.json 里都是**逻辑像素**，这里负责乘上 DPI 换成物理像素。
    /// </summary>
    public static class WindowPlacement
    {
        public const string Center = "center";
        public const string Remember = "remember";
        public const string Manual = "manual";

        /// <summary>
        /// 按设置算窗口矩形（物理像素）。
        /// </summary>
        /// <param name="options">settings.json 的 window 段，可空（= 居中）。</param>
        /// <param name="dpiScale">当前 DPI 缩放（逻辑 → 物理）。</param>
        /// <param name="currentSize">窗口当前（已按 DPI 缩放好的）尺寸，记大小时会被覆盖。</param>
        /// <param name="workAreas">各屏幕工作区（物理像素）。</param>
        /// <param name="primaryIndex">主屏在 workAreas 里的下标。</param>
        public static Rectangle Compute(
            WindowOptions? options,
            float dpiScale,
            Size currentSize,
            Rectangle[] workAreas,
            int primaryIndex)
        {
            var scale = dpiScale <= 0F ? 1F : dpiScale;
            var primary = PrimaryWorkArea(workAreas, primaryIndex);
            var placement = (options?.Placement ?? Center).Trim().ToLowerInvariant();

            var size = currentSize;
            if (options != null && options.RememberSize && options.Width is int width && options.Height is int height)
            {
                size = new Size(ToPhysical(width, scale), ToPhysical(height, scale));
            }

            // manual / remember 都用 x、y；没写就退回居中（第一次运行、或文件被清空）。
            var desired = options != null && options.X is int x && options.Y is int y
                ? new Point(ToPhysical(x, scale), ToPhysical(y, scale))
                : (Point?)null;

            if (desired == null)
            {
                size = Fit(size, primary.Size);
                return new Rectangle(
                    primary.Left + Math.Max(0, (primary.Width - size.Width) / 2),
                    primary.Top + Math.Max(0, (primary.Height - size.Height) / 2),
                    size.Width,
                    size.Height);
            }

            var workArea = workAreas.Length == 0 ? primary : NearestWorkArea(desired.Value, workAreas);
            size = Fit(size, workArea.Size);
            return ClampInto(new Rectangle(desired.Value, size), workArea);
        }

        /// <summary>把窗口整个夹进工作区（窗口比工作区还大时先缩小，再贴左上角）。</summary>
        public static Rectangle ClampInto(Rectangle window, Rectangle workArea)
        {
            var size = Fit(window.Size, workArea.Size);
            var left = Math.Max(workArea.Left, Math.Min(window.Left, workArea.Right - size.Width));
            var top = Math.Max(workArea.Top, Math.Min(window.Top, workArea.Bottom - size.Height));
            return new Rectangle(left, top, size.Width, size.Height);
        }

        /// <summary>包含该点的屏幕；没有就取离它最近的那块工作区。</summary>
        public static Rectangle NearestWorkArea(Point point, Rectangle[] workAreas)
        {
            foreach (var area in workAreas)
            {
                if (area.Contains(point))
                {
                    return area;
                }
            }

            var best = workAreas[0];
            var bestDistance = long.MaxValue;
            foreach (var area in workAreas)
            {
                var dx = point.X < area.Left ? area.Left - point.X : (point.X > area.Right ? point.X - area.Right : 0);
                var dy = point.Y < area.Top ? area.Top - point.Y : (point.Y > area.Bottom ? point.Y - area.Bottom : 0);
                var distance = ((long)dx * dx) + ((long)dy * dy);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = area;
                }
            }

            return best;
        }

        private static Rectangle PrimaryWorkArea(Rectangle[] workAreas, int primaryIndex)
        {
            if (workAreas.Length == 0)
            {
                return new Rectangle(0, 0, 1920, 1040);
            }

            if (primaryIndex < 0 || primaryIndex >= workAreas.Length)
            {
                return workAreas[0];
            }

            return workAreas[primaryIndex];
        }

        private static Size Fit(Size size, Size limit)
        {
            return new Size(
                Math.Max(1, Math.Min(size.Width, limit.Width)),
                Math.Max(1, Math.Min(size.Height, limit.Height)));
        }

        private static int ToPhysical(int logical, float scale)
        {
            return (int)Math.Round(logical * scale, MidpointRounding.AwayFromZero);
        }
    }
}
