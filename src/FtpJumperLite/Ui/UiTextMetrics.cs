using System;
using System.Drawing;
using System.Windows.Forms;

namespace FtpJumperLite.Ui
{
    /// <summary>
    /// 文字量测 / 对话框宽度适配（纯计算，不碰窗体）。
    /// 目的：自定义字体可能比"微软雅黑 UI"宽得多，固定宽度的按钮、下拉框、标签会把文字裁掉。
    /// 规则：按**实际字体**量出所需宽度，对话框跟着变宽（有上限），到上限后再由标签换行。
    /// </summary>
    public static class UiTextMetrics
    {
        /// <summary>量一段文字在当前字体下的宽度（像素，不含额外内边距）。</summary>
        public static int MeasureWidth(Font font, string? text)
        {
            if (font == null || string.IsNullOrEmpty(text))
            {
                return 0;
            }

            var size = TextRenderer.MeasureText(
                text,
                font,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding);
            return Math.Max(0, size.Width);
        }

        /// <summary>量一组文字里最宽的一个。</summary>
        public static int WidestOf(Font font, params string[] texts)
        {
            var widest = 0;
            foreach (var text in texts)
            {
                widest = Math.Max(widest, MeasureWidth(font, text));
            }

            return widest;
        }

        /// <summary>
        /// 算出内容区该有多宽：至少设计宽度，最多不超过 maxContentWidth（屏幕放不下时到上限为止）。
        /// </summary>
        /// <param name="designContentWidth">设计稿里的内容宽度（逻辑像素已缩放）。</param>
        /// <param name="requiredContentWidth">按文字量出来的最小需求宽度。</param>
        /// <param name="maxContentWidth">屏幕允许的最大内容宽度。</param>
        public static int FitContentWidth(int designContentWidth, int requiredContentWidth, int maxContentWidth)
        {
            var width = Math.Max(designContentWidth, requiredContentWidth);
            if (maxContentWidth > 0)
            {
                width = Math.Min(width, maxContentWidth);
            }

            return Math.Max(1, width);
        }

        /// <summary>按钮/下拉这类"有固定文字"的控件宽度：设计宽度与"文字 + 内边距"取大者。</summary>
        public static int FitControlWidth(Font font, int designWidth, int horizontalPadding, string text)
        {
            var needed = MeasureWidth(font, text) + Math.Max(0, horizontalPadding);
            return Math.Max(designWidth, needed);
        }
    }
}
