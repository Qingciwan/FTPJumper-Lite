using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FtpJumperLite.Ui
{
    /// <summary>
    /// Win11 风格的扁平圆角按钮（自绘）。底部工具条的三个按钮用它，避免"卡片 + 立体按钮"的风格割裂。
    /// 只负责画法与悬停/按下状态；尺寸行为仍由 Button 的 AutoSize / MinimumSize 决定（与原来一致）。
    /// </summary>
    public sealed class Win11Button : Button
    {
        private bool _hover;
        private bool _pressed;
        private bool _glassBackdrop;

        public Win11Button()
        {
            SetStyle(
                ControlStyles.UserPaint
                | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor,
                true);

            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
        }

        /// <summary>DPI 相对 96 的倍数（由 MainForm 注入；DeviceDpi 在本进程里不可靠）。</summary>
        public float DpiScale { get; set; } = 1F;

        public UiPalette Palette { get; set; } = UiPalette.Light();

        /// <summary>
        /// 主窗体启用亚克力毛玻璃时为 true：圆角矩形外面的四个角留给 DWM 的毛玻璃（不能自己涂不透明底）。
        /// 普通模式仍是原来的纯色底。
        /// </summary>
        /// <remarks>
        /// 起初按 SubjectListControl 的做法把 BackColor 设成 Transparent。实测在按钮上行不通：
        /// WinForms 的"透明底"是让父容器重画一遍自己的背景（PaintTransparentBackground），走 GDI+，写出来的
        /// alpha 是 255（不透明）；同时也试过 g.Clear(Color.FromArgb(0, FormBack))，同样不透明。
        /// 结果是圆角外面仍然保留原始的 FormBack 深色，在 DWM 合成出来的毛玻璃上多出一个深色方块（"圆角多了一圈"）。
        /// 最终做法：毛玻璃模式下用 GDI 的 FillRect 清底（Graphics.GetHdc → user32!FillRect）。GDI 填充在
        /// DIB 里留下的 alpha 字节是 0，经双缓冲 Blit 到窗口表面后 DWM 才会在这些像素上显示毛玻璃。
        /// </remarks>
        public bool GlassBackdrop
        {
            get => _glassBackdrop;
            set
            {
                if (_glassBackdrop == value)
                {
                    return;
                }

                _glassBackdrop = value;
                BackColor = _glassBackdrop ? Color.Transparent : Palette.FormBack;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            if (_glassBackdrop)
            {
                // 只能用 GDI 清底：GDI+（Clear / 填充）写入的 alpha 是 255，DWM 不会把它当透明。
                FillBackdropWithGdi(g);
            }
            else
            {
                g.Clear(Palette.FormBack);
            }

            var radius = Math.Max(2, MainForm.ScaleFor(6, DpiScale));
            var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));

            var fill = !Enabled
                ? Palette.CardBack
                : _pressed
                    ? Palette.CardPressed
                    : _hover
                        ? Palette.CardHover
                        : Palette.CardBack;

            using (var path = RoundedRect(rect, radius))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(Palette.CardBorder, 1F))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            if (Focused && Enabled)
            {
                using (var path = RoundedRect(Rectangle.Inflate(rect, -1, -1), Math.Max(2, radius - 1)))
                using (var pen = new Pen(Palette.Accent, Math.Max(1, MainForm.ScaleFor(2, DpiScale))))
                {
                    g.DrawPath(pen, path);
                }
            }

            var textColor = Enabled ? Palette.TitleText : Palette.SubText;
            TextRenderer.DrawText(
                g,
                Text,
                Font,
                rect,
                textColor,
                TextFormatFlags.HorizontalCenter
                | TextFormatFlags.VerticalCenter
                | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPrefix
                | TextFormatFlags.NoPadding);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _pressed = false;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateSolidBrush(int colorRef);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll")]
        private static extern int FillRect(IntPtr hdc, ref NativeRect rect, IntPtr hBrush);

        /// <summary>
        /// 毛玻璃模式下的清底：走 GDI 的 FillRect，让缓冲里圆角外的像素 alpha 保持 0（DWM 只在 alpha=0 的地方显示亚克力）。
        /// 用 GDI+ 的 Clear 或父容器透明底重绘都会写成 alpha=255，DWM 就把它当不透明背景画，圆角外又出现深色方块。
        /// </summary>
        private void FillBackdropWithGdi(Graphics g)
        {
            var hdc = g.GetHdc();
            try
            {
                var brush = CreateSolidBrush(ColorTranslator.ToWin32(Palette.FormBack));
                if (brush == IntPtr.Zero)
                {
                    return;
                }

                try
                {
                    var rect = new NativeRect { Left = 0, Top = 0, Right = Width, Bottom = Height };
                    FillRect(hdc, ref rect, brush);
                }
                finally
                {
                    DeleteObject(brush);
                }
            }
            finally
            {
                g.ReleaseHdc(hdc);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return path;
            }

            var r = Math.Max(0, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2));
            if (r <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }

            var d = r * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
