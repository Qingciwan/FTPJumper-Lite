using System;
using Newtonsoft.Json;

namespace FtpJumperLite.Models
{
    /// <summary>
    /// settings.json 的根结构（个性化配置）。与 subjects.json 放在同一目录。
    /// 约定：这里只放"界面/个性化"配置；每科的颜色与纹理属于科目数据，写在 subjects.json 里。
    /// </summary>
    public sealed class UiSettings
    {
        [JsonProperty("version")]
        public int Version { get; set; } = 1;

        /// <summary>主题模式：system（跟随系统，默认）/ light / dark / custom。</summary>
        [JsonProperty("theme")]
        public string Theme { get; set; } = "system";

        /// <summary>全局字号缩放（百分比整数，60~200，100 = 默认）。</summary>
        [JsonProperty("fontScale")]
        public int FontScale { get; set; } = 100;

        /// <summary>
        /// 界面字体家族名（可留空 = 微软雅黑 UI）。只有在系统里已安装的字体才能只写名字；
        /// 未安装的字体请配合 <see cref="FontFile"/> 一起用。
        /// </summary>
        [JsonProperty("fontFamily")]
        public string? FontFamily { get; set; }

        /// <summary>
        /// 自定义字体文件（相对 settings.json 所在目录或 exe 目录，也可写绝对路径）。
        /// 例如把 Blueaka.ttf 放在 exe 旁边，写 "fontFile": "Blueaka.ttf"。
        /// 文件存在且能加载时优先于 fontFamily。
        /// </summary>
        [JsonProperty("fontFile")]
        public string? FontFile { get; set; }

        /// <summary>
        /// 主窗体毛玻璃（Windows 10 1803+ 的亚克力）：true = 深色系主题下让窗口底色透出背后被模糊的桌面/窗口。
        /// 默认 false（纯色）。浅色系主题、远程桌面、老系统或调用失败时自动保持纯色。
        /// </summary>
        [JsonProperty("acrylic")]
        public bool Acrylic { get; set; }

        /// <summary>调色板覆盖（可全部留空）。</summary>
        [JsonProperty("palette")]
        public PaletteOverrides? Palette { get; set; }

        /// <summary>启动时的窗口位置/尺寸（可整段省略 = 主屏居中）。</summary>
        [JsonProperty("window")]
        public WindowOptions? Window { get; set; }

        public static UiSettings CreateDefault()
        {
            return new UiSettings();
        }

        /// <summary>把外部输入（手改的 json / 设置窗口）收敛到合法值，返回被修正项的说明（空 = 无需修正）。</summary>
        public string Normalize()
        {
            var notes = string.Empty;

            var theme = (Theme ?? "").Trim().ToLowerInvariant();
            if (theme != "system" && theme != "light" && theme != "dark" && theme != "custom")
            {
                if (theme.Length > 0)
                {
                    notes += "theme=" + Theme + " 不认识，已回退为 system；";
                }

                theme = "system";
            }

            Theme = theme;

            if (FontScale < 60 || FontScale > 200)
            {
                notes += "fontScale=" + FontScale + " 超出 60~200，已夹紧；";
                FontScale = Math.Max(60, Math.Min(200, FontScale <= 0 ? 100 : FontScale));
            }

            if (Version <= 0)
            {
                Version = 1;
            }

            FontFamily = TrimOrNull(FontFamily);
            FontFile = TrimOrNull(FontFile);

            if (Window != null)
            {
                notes += Window.Normalize();
            }

            return notes;
        }

        private static string? TrimOrNull(string? value)
        {
            if (value == null)
            {
                return null;
            }

            var trimmed = value.Trim();
            return trimmed.Length == 0 ? null : trimmed;
        }
    }

    /// <summary>
    /// 启动时的窗口位置与尺寸（settings.json 的 "window" 段，整段可省略）。
    /// 坐标与尺寸都用**逻辑像素**（与程序里其它尺寸一致；175% 缩放下 100 = 屏幕上 175 个物理像素）。
    /// </summary>
    public sealed class WindowOptions
    {
        /// <summary>center（默认，主屏居中）/ remember（记住上次关闭时的位置）/ manual（用 x、y）。</summary>
        [JsonProperty("placement")]
        public string Placement { get; set; } = "center";

        /// <summary>manual 时的左上角 X（逻辑像素；remember 模式会自动写回）。</summary>
        [JsonProperty("x")]
        public int? X { get; set; }

        /// <summary>manual 时的左上角 Y（逻辑像素）。</summary>
        [JsonProperty("y")]
        public int? Y { get; set; }

        /// <summary>是否记住窗口大小（remember 模式写回宽高）。</summary>
        [JsonProperty("rememberSize")]
        public bool RememberSize { get; set; }

        /// <summary>记住的窗口宽度（逻辑像素；仅 rememberSize = true 时使用/写回）。</summary>
        [JsonProperty("width")]
        public int? Width { get; set; }

        /// <summary>记住的窗口高度（逻辑像素）。</summary>
        [JsonProperty("height")]
        public int? Height { get; set; }

        public string Normalize()
        {
            var notes = string.Empty;
            var placement = (Placement ?? "").Trim().ToLowerInvariant();
            if (placement != "center" && placement != "remember" && placement != "manual")
            {
                if (placement.Length > 0)
                {
                    notes += "window.placement=" + Placement + " 不认识，已回退为 center；";
                }

                placement = "center";
            }

            Placement = placement;

            // 坐标允许为负（副屏在主屏左侧），只挡明显不可能的值；尺寸必须为正。
            X = Clamp(X, -100000, 100000, "window.x", ref notes);
            Y = Clamp(Y, -100000, 100000, "window.y", ref notes);
            Width = Clamp(Width, 100, 100000, "window.width", ref notes);
            Height = Clamp(Height, 100, 100000, "window.height", ref notes);

            if (!RememberSize)
            {
                // 不记大小就别留着旧值，免得下次误用。
                Width = null;
                Height = null;
            }

            return notes;
        }

        private static int? Clamp(int? value, int min, int max, string key, ref string notes)
        {
            if (value == null)
            {
                return null;
            }

            if (value.Value < min || value.Value > max)
            {
                notes += key + "=" + value.Value + " 超出范围，已夹紧；";
                return Math.Max(min, Math.Min(max, value.Value));
            }

            return value;
        }
    }

    /// <summary>
    /// 调色板覆盖：light / dark 分别覆盖内置的浅色 / 深色调色板（跟随系统、浅色、深色模式生效）；
    /// custom 只属于「自定义调色板」模式（theme = custom），可只写一侧，另一侧自动推导。
    /// </summary>
    public sealed class PaletteOverrides
    {
        [JsonProperty("light")]
        public ThemeColors? Light { get; set; }

        [JsonProperty("dark")]
        public ThemeColors? Dark { get; set; }

        /// <summary>自定义主题（仅 theme = custom 时生效）：可只写浅色或只写深色一侧，缺的一侧按语义角色推导。</summary>
        [JsonProperty("custom")]
        public ThemeColors? Custom { get; set; }
    }

    /// <summary>
    /// 一套主题的 11 个颜色（都写成 "#RRGGBB"）。所有字段可空：只覆盖写到的键，其余用内置值。
    /// </summary>
    public sealed class ThemeColors
    {
        [JsonProperty("formBack")]
        public string? FormBack { get; set; }

        [JsonProperty("cardBack")]
        public string? CardBack { get; set; }

        [JsonProperty("cardBorder")]
        public string? CardBorder { get; set; }

        [JsonProperty("cardHover")]
        public string? CardHover { get; set; }

        [JsonProperty("cardPressed")]
        public string? CardPressed { get; set; }

        [JsonProperty("titleText")]
        public string? TitleText { get; set; }

        [JsonProperty("subText")]
        public string? SubText { get; set; }

        [JsonProperty("accent")]
        public string? Accent { get; set; }

        [JsonProperty("scrollThumb")]
        public string? ScrollThumb { get; set; }

        [JsonProperty("scrollThumbHover")]
        public string? ScrollThumbHover { get; set; }

        [JsonProperty("hintText")]
        public string? HintText { get; set; }

        /// <summary>是否一个键都没写。</summary>
        [JsonIgnore]
        public bool IsEmpty =>
            FormBack == null && CardBack == null && CardBorder == null && CardHover == null
            && CardPressed == null && TitleText == null && SubText == null && Accent == null
            && ScrollThumb == null && ScrollThumbHover == null && HintText == null;
    }
}
