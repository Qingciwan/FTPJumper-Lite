using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using FtpJumperLite.Models;
using FtpJumperLite.Services;

namespace FtpJumperLite.Ui
{
    /// <summary>
    /// 设置窗口：主题模式 + 全局字号 + 界面字体。
    /// 每科颜色/纹理仍在 subjects.json 里手工配置；"简易 JSON 编辑器"是后续阶段的事。
    /// 尺寸全部按传入的 DPI 缩放手工排布 —— 与主窗体一致的"逻辑像素 + Scale"路子。
    /// </summary>
    public sealed class SettingsForm : Form
    {
        private readonly RadioButton _system;
        private readonly RadioButton _light;
        private readonly RadioButton _dark;
        private readonly RadioButton _custom;
        private readonly RadioButton _placeCenter;
        private readonly RadioButton _placeRemember;
        private readonly RadioButton _placeManual;
        private readonly NumericUpDown _windowX;
        private readonly NumericUpDown _windowY;
        private readonly CheckBox _rememberSize;
        private readonly CheckBox _acrylic;
        private readonly NumericUpDown _fontScale;
        private readonly UiSettings _original;
        private readonly UiPalette _palette;
        private readonly float _dpiScale;
        private readonly string? _baseDirectory;
        private readonly Label _fontLabel;
        private readonly Font _dialogFont;
        private string? _pendingFontFile;
        private string? _pendingFontFamily;

        public SettingsForm(UiSettings? current, UiPalette palette, float dpiScale, UiFontSet fonts, string? configDirectory)
        {
            _original = current ?? UiSettings.CreateDefault();
            _palette = palette;
            _dpiScale = dpiScale <= 0F ? 1F : dpiScale;
            _baseDirectory = configDirectory;
            _pendingFontFile = _original.FontFile;
            _pendingFontFamily = _original.FontFamily;

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Text = "设置";
            AppIcon.ApplyTo(this);
            BackColor = palette.FormBack;
            ForeColor = palette.TitleText;
            _dialogFont = fonts.Create(10F);
            Font = _dialogFont;
            ClientSize = new Size(S(360), S(320));

            var y = S(16);
            Controls.Add(MakeLabel("主题", y));
            y += S(24);

            // 主题单选必须独占一个容器：WinForms 里"同一个父容器内的 RadioButton 互斥"，
            // 和"启动位置"那组放在一起的话，选主题会把位置选择取消掉（反之亦然）。
            var themeGroup = MakeRadioGroup(y, S(112));
            _system = MakeRadio(themeGroup, "跟随系统", 0);
            _light = MakeRadio(themeGroup, "浅色", S(28));
            _dark = MakeRadio(themeGroup, "深色", S(56));
            _custom = MakeRadio(themeGroup, "自定义调色板（写在 palette.custom）", S(84));
            y += S(112) + S(4);

            // palette.custom 还是空的时候选「自定义」不会有任何变化，这里直接说清楚，免得以为设置没生效。
            var customPalette = _original.Palette?.Custom;
            if (customPalette == null || customPalette.IsEmpty)
            {
                var hint = new Label
                {
                    Left = S(24),
                    Top = y,
                    AutoSize = true,
                    MaximumSize = new Size(S(320), 0),
                    ForeColor = _palette.SubText,
                    BackColor = _palette.FormBack,
                    Text = "（palette.custom 还是空的：选它目前和「跟随系统」一样，先在 settings.json 里写颜色）"
                };
                Controls.Add(hint);
                y = hint.Bottom + S(10);
            }

            // 标签单独一行、输入框在它下面；间距按标签实际高度算，别让字贴在框上。
            var fontScaleLabel = MakeLabel("字号（60~200，100 = 默认）", y);
            Controls.Add(fontScaleLabel);
            y = fontScaleLabel.Bottom + S(8);

            _fontScale = new NumericUpDown
            {
                Left = S(18),
                Top = y,
                Width = S(90),
                Minimum = 60,
                Maximum = 200,
                Value = Math.Max(60, Math.Min(200, _original.FontScale)),
                BackColor = palette.CardBack,
                ForeColor = palette.TitleText,
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(_fontScale);
            y += S(52);

            // 启动位置：居中 / 记住上次 / 自定义坐标。
            Controls.Add(MakeLabel("启动位置", y));
            y += S(24);

            var placement = (_original.Window?.Placement ?? WindowPlacement.Center).Trim().ToLowerInvariant();
            var placeGroup = MakeRadioGroup(y, S(28));
            _placeCenter = MakeRadio(placeGroup, "居中", 0, S(6));
            _placeRemember = MakeRadio(placeGroup, "记住上次", 0, S(110));
            _placeManual = MakeRadio(placeGroup, "自定义", 0, S(230));
            _placeCenter.Checked = placement == WindowPlacement.Center || placement.Length == 0;
            _placeRemember.Checked = placement == WindowPlacement.Remember;
            _placeManual.Checked = placement == WindowPlacement.Manual;
            _placeCenter.CheckedChanged += (_, _) => UpdatePlacementControls();
            _placeRemember.CheckedChanged += (_, _) => UpdatePlacementControls();
            _placeManual.CheckedChanged += (_, _) => UpdatePlacementControls();
            y += S(28) + S(6);

            y += S(34);
            Controls.Add(MakeLabel("X", y + S(3), S(24)));
            _windowX = MakeNumber(y, S(48), _original.Window?.X);
            Controls.Add(MakeLabel("Y", y + S(3), S(150)));
            _windowY = MakeNumber(y, S(174), _original.Window?.Y);
            y += S(34);

            _rememberSize = new CheckBox
            {
                Text = "同时记住窗口大小",
                Left = S(24),
                Top = y,
                AutoSize = true,
                ForeColor = palette.TitleText,
                BackColor = palette.FormBack,
                Checked = _original.Window?.RememberSize ?? false
            };
            Controls.Add(_rememberSize);
            y = _rememberSize.Bottom + S(14);

            // 主窗体毛玻璃（亚克力）：只影响主窗体，对话框保持纯色。
            _acrylic = new CheckBox
            {
                Text = "主窗体毛玻璃效果（亚克力）",
                Left = S(24),
                Top = y,
                AutoSize = true,
                MaximumSize = new Size(S(326), 0),
                ForeColor = palette.TitleText,
                BackColor = palette.FormBack,
                Checked = _original.Acrylic
            };
            Controls.Add(_acrylic);
            y = _acrylic.Bottom + S(4);

            var acrylicHint = new Label
            {
                Left = S(40),
                Top = y,
                AutoSize = true,
                MaximumSize = new Size(S(310), 0),
                ForeColor = palette.SubText,
                BackColor = palette.FormBack,
                Text = "让主窗体底色透出背后被模糊的桌面 / 窗口。仅深色系主题生效；"
                       + "Windows 10 1803 及以上可用，远程桌面或老系统自动退回纯色。"
            };
            Controls.Add(acrylicHint);
            y = acrylicHint.Bottom + S(14);

            // 界面字体：默认是微软雅黑 UI；可以选一个未安装的 .ttf/.otf 文件（随程序分发即可）。
            Controls.Add(MakeLabel("界面字体（可选未安装的字体文件）", y));
            y += S(24);

            _fontLabel = new Label
            {
                Left = S(18),
                Top = y,
                AutoSize = true,
                MaximumSize = new Size(S(324), 0),
                ForeColor = palette.SubText,
                BackColor = palette.FormBack,
                Text = DescribeCurrent(fonts)
            };
            Controls.Add(_fontLabel);
            y = _fontLabel.Bottom + S(10);

            var chooseFont = new Win11Button
            {
                Text = "选择字体文件…",
                Left = S(18),
                Top = y,
                Width = UiTextMetrics.FitControlWidth(_dialogFont, S(140), S(28), "选择字体文件…"),
                Height = S(32),
                Palette = palette,
                DpiScale = _dpiScale
            };
            chooseFont.Click += (_, _) => ChooseFontFile();

            var resetFont = new Win11Button
            {
                Text = "恢复默认",
                Top = y,
                Width = UiTextMetrics.FitControlWidth(_dialogFont, S(100), S(28), "恢复默认"),
                Height = S(32),
                Palette = palette,
                DpiScale = _dpiScale
            };
            resetFont.Click += (_, _) => ResetFontToDefault();
            resetFont.Left = chooseFont.Right + S(10);

            Controls.Add(chooseFont);
            Controls.Add(resetFont);
            y += S(44);

            var ok = new Win11Button
            {
                Text = "确定",
                Left = S(160),
                Top = y,
                Width = S(88),
                Height = S(32),
                Palette = palette,
                DpiScale = _dpiScale,
                DialogResult = DialogResult.OK
            };
            var cancel = new Win11Button
            {
                Text = "取消",
                Left = S(256),
                Top = y,
                Width = S(88),
                Height = S(32),
                Palette = palette,
                DpiScale = _dpiScale,
                DialogResult = DialogResult.Cancel
            };
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;

            // 内容放进可滚动面板、按钮固定底部：高 DPI + 自定义字体下内容会超出屏幕，
            // 固定高度会把「确定/取消」顶出客户区（回归测试抓过 bottom=979 > client=963）。
            var content = new Panel
            {
                AutoScroll = true,
                BackColor = palette.FormBack,
                Location = Point.Empty
            };
            var movable = new List<Control>();
            foreach (Control child in Controls)
            {
                if (child != ok && child != cancel)
                {
                    movable.Add(child);
                }
            }

            foreach (var child in movable)
            {
                Controls.Remove(child);
                content.Controls.Add(child);
            }

            Controls.Add(content);
            Controls.Add(ok);
            Controls.Add(cancel);

            // 高度按内容算（高 DPI 下标签可能换行），再夹到屏幕可用区；内容超出就由面板滚动。
            var desiredHeight = y + S(52);
            var work = Screen.PrimaryScreen?.WorkingArea.Height ?? 1080;
            var nonClient = Height - ClientSize.Height;
            var maxClient = Math.Max(S(220), work - nonClient - S(24));
            ClientSize = new Size(S(360), Math.Min(desiredHeight, maxClient));

            SelectCurrentTheme();
            UpdatePlacementControls();
            LayoutChrome(content, ok, cancel);
            Resize += (_, _) => LayoutChrome(content, ok, cancel);
        }

        /// <summary>内容面板占满按钮栏以上；两个按钮贴右下（尺寸随窗口变）。</summary>
        private void LayoutChrome(Panel content, Win11Button ok, Win11Button cancel)
        {
            var barHeight = S(52);
            var clientWidth = ClientSize.Width;
            var clientHeight = ClientSize.Height;

            content.Bounds = new Rectangle(0, 0, clientWidth, Math.Max(S(120), clientHeight - barHeight));

            var buttonTop = Math.Max(content.Bottom + S(10), clientHeight - barHeight + S(10));
            var rightMargin = S(18);
            cancel.Left = clientWidth - rightMargin - cancel.Width;
            ok.Left = cancel.Left - S(10) - ok.Width;
            ok.Top = buttonTop;
            cancel.Top = buttonTop;
        }

        /// <summary>确定后用户的选择（调色板覆盖原样保留，本窗口不改它）。</summary>
        public UiSettings Result
        {
            get
            {
                var theme = _light.Checked
                    ? "light"
                    : _dark.Checked
                        ? "dark"
                        : _custom.Checked
                            ? "custom"
                            : "system";

                return new UiSettings
                {
                    Version = _original.Version,
                    Theme = theme,
                    FontScale = (int)_fontScale.Value,
                    FontFamily = _pendingFontFamily,
                    FontFile = _pendingFontFile,
                    Acrylic = _acrylic.Checked,
                    Palette = _original.Palette,
                    Window = new WindowOptions
                    {
                        Placement = _placeManual.Checked
                            ? WindowPlacement.Manual
                            : _placeRemember.Checked
                                ? WindowPlacement.Remember
                                : WindowPlacement.Center,
                        X = (int)_windowX.Value,
                        Y = (int)_windowY.Value,
                        RememberSize = _rememberSize.Checked,
                        // 宽高由主窗口关闭时按实际尺寸写回，这里先沿用原值。
                        Width = _original.Window?.Width,
                        Height = _original.Window?.Height
                    }
                };
            }
        }

        private string DescribeCurrent(UiFontSet fonts)
        {
            if (!string.IsNullOrEmpty(_pendingFontFile))
            {
                return fonts.DisplayName + "  ← " + _pendingFontFile;
            }

            return fonts.DisplayName;
        }

        private void ChooseFontFile()
        {
            // 不用系统文件对话框：装了 Nahimic / Alienware Sound Center 的机器上，
            // 那个对话框会让注入的 NahimicOSD.dll 把进程直接搞崩（实测 0xC0000005、无日志）。
            // 内置选择器只走纯文件 API，不碰外壳扩展与 OLE。
            AppLogger.Info("界面字体：打开内置字体选择器…");

            using (var picker = new FontPickerForm(_palette, _dpiScale, _baseDirectory))
            {
                if (picker.ShowDialog(this) != DialogResult.OK || string.IsNullOrEmpty(picker.SelectedPath))
                {
                    AppLogger.Info("界面字体：取消选择");
                    return;
                }

                TryApplyFontFile(picker.SelectedPath!);
            }
        }

        /// <summary>
        /// 加载并预览一个字体文件。任何失败都只影响这一次选择：窗口保持原样、pending 状态不变。
        /// 走得通的两条入口：文件对话框（选择字体文件…）和把字体文件拖进窗口。
        /// </summary>
        private void TryApplyFontFile(string fileName)
        {
            try
            {
                TryApplyFontFileCore(fileName);
            }
            catch (Exception ex)
            {
                // 最后一道兜底：任何意外都只弹提示，不让整个程序崩掉。
                AppLogger.Error("界面字体：处理 " + fileName + " 时出错 → " + ex);
                MessageBox.Show(
                    this,
                    "换字体时出错，已保留原来的字体：\r\n\r\n" + ex.Message,
                    "字体不可用",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        private void TryApplyFontFileCore(string fileName)
        {
            AppLogger.Info("界面字体：用户选择 " + fileName);

            UiFontSet loaded;
            try
            {
                // LoadFile 内部先做结构校验（非字体/截断文件在这一步就会被挡住），
                // 只有通过校验才会真正调用 GDI+ 的 AddFontFile。
                loaded = UiFontSet.LoadFile(fileName);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("界面字体：这个文件用不了 " + fileName + " → " + ex.Message);
                MessageBox.Show(
                    this,
                    "这个字体文件用不了：\r\n\r\n" + ex.Message,
                    "字体不可用",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            var storable = UiFontSet.MakeStorablePath(fileName, _baseDirectory);

            // 先预览，成功后才改 pending 状态：失败时窗口保持原样，不会留下半套配置。
            try
            {
                ApplyPreviewFont(loaded);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("界面字体：预览失败 " + fileName + " → " + ex.Message);
                MessageBox.Show(
                    this,
                    "预览这个字体时出错，已保留原来的字体：\r\n\r\n" + ex.Message,
                    "字体不可用",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            _pendingFontFile = storable;
            _pendingFontFamily = loaded.FamilyName;
            _fontLabel.Text = loaded.DisplayName + "  ← " + storable;
        }

        private void ResetFontToDefault()
        {
            _pendingFontFile = null;
            _pendingFontFamily = null;
            try
            {
                ApplyPreviewFont(UiFontSet.Default);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("界面字体：恢复默认字体预览失败 → " + ex.Message);
            }

            _fontLabel.Text = UiFontSet.Default.DisplayName;
        }

        /// <summary>立刻用选中的字体重绘本窗口，让老师先看一眼效果。</summary>
        private void ApplyPreviewFont(UiFontSet set)
        {
            if (IsDisposed)
            {
                return;
            }

            var old = Font;
            Font = set.Create(10F);
            if (old != null && !ReferenceEquals(old, Control.DefaultFont))
            {
                old.Dispose();
            }

            PerformLayout();
            Invalidate(true);
        }

        private void SelectCurrentTheme()
        {
            var mode = (_original.Theme ?? "system").Trim().ToLowerInvariant();
            switch (mode)
            {
                case "light":
                    _light.Checked = true;
                    break;
                case "dark":
                    _dark.Checked = true;
                    break;
                case "custom":
                    _custom.Checked = true;
                    break;
                default:
                    _system.Checked = true;
                    break;
            }
        }

        private Label MakeLabel(string text, int top, int? left = null)
        {
            // AutoSize：Label 的默认高度是硬编码 23px，不随 DPI 变；
            // 高 DPI 下字体会长到 27px+，固定高度会把文字裁掉。MaximumSize 只限宽度，到边自动换行。
            return new Label
            {
                Text = text,
                Left = left ?? S(18),
                Top = top,
                AutoSize = true,
                MaximumSize = new Size(S(330), 0),
                ForeColor = ForeColor,
                BackColor = BackColor
            };
        }

        /// <summary>启动位置用的坐标输入框（逻辑像素，可负 = 副屏在主屏左侧）。</summary>
        private NumericUpDown MakeNumber(int top, int left, int? value)
        {
            var box = new NumericUpDown
            {
                Left = left,
                Top = top,
                Width = S(90),
                Minimum = -100000,
                Maximum = 100000,
                Value = Math.Max(-100000, Math.Min(100000, value ?? 0)),
                BackColor = _palette.CardBack,
                ForeColor = _palette.TitleText,
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(box);
            return box;
        }

        /// <summary>只有「自定义」才允许改坐标；「记住上次」和「自定义」才有「记住大小」的意义。</summary>
        private void UpdatePlacementControls()
        {
            if (_windowX == null || _windowY == null || _rememberSize == null)
            {
                return;
            }

            var manual = _placeManual.Checked;
            _windowX.Enabled = manual;
            _windowY.Enabled = manual;
            _rememberSize.Enabled = !_placeCenter.Checked;
        }

        /// <summary>给一组 RadioButton 用的独立容器（同容器内的单选框才会互斥）。</summary>
        private Panel MakeRadioGroup(int top, int height)
        {
            var panel = new Panel
            {
                Left = S(18),
                Top = top,
                Width = S(324),
                Height = height,
                BackColor = _palette.FormBack
            };
            Controls.Add(panel);
            return panel;
        }

        private RadioButton MakeRadio(Control parent, string text, int top, int? left = null)
        {
            // 同上：RadioButton 默认尺寸也是硬编码（104×24），必须让它自己跟着字体长高。
            var radio = new RadioButton
            {
                Text = text,
                Left = left ?? S(6),
                Top = top,
                AutoSize = true,
                MaximumSize = new Size(S(320), 0),
                ForeColor = ForeColor,
                BackColor = BackColor
            };
            parent.Controls.Add(radio);
            return radio;
        }

        private int S(int logicalPixels)
        {
            return MainForm.ScaleFor(logicalPixels, _dpiScale);
        }
    }
}
