using System;
using System.Drawing;
using System.Windows.Forms;
using FtpJumperLite.Models;

namespace FtpJumperLite.Ui
{
    /// <summary>
    /// 科目编辑器（新增 / 修改同一套表单，字段级，不做自由 JSON 编辑）。
    /// 高 DPI 约定：
    ///  * 所有尺寸都按 dpiScale 换算（不要用固定像素）；
    ///  * 标签/单选钮一律 AutoSize —— 它们的默认高度是硬编码像素，高 DPI 下会把文字裁掉；
    ///  * 窗口高度按"内容实际高度"算，并夹到屏幕可用区内；内容放不下时内容区可滚动，
    ///    按钮始终固定在客户区底部（不会像以前那样被顶出去）。
    /// 保存路径由调用方交给 ConfigStore.TryAddSubject / TryUpdateSubject：整份校验通过才落盘。
    /// </summary>
    public sealed class SubjectEditorForm : Form
    {
        private const int RowHeight = 42;
        private const int DialogWidth = 430;
        private const int FieldWidth = 374;
        private const int ButtonBarHeight = 52;

        /// <summary>标签与它下面输入框的间距（太小会显得字贴在框上）。</summary>
        private const int LabelGap = 8;

        /// <summary>一行结束到下一行标签的间距。</summary>
        private const int RowGap = 14;

        private readonly UiPalette _palette;
        private readonly float _dpiScale;
        private readonly Subject? _existing;
        private readonly Font _dialogFont;
        private readonly int _contentWidth;
        private readonly int _clientWidth;
        private readonly TextBox _id;
        private readonly TextBox _name;
        private readonly TextBox _host;
        private readonly NumericUpDown _port;
        private readonly TextBox _user;
        private readonly TextBox _password;
        private readonly TextBox _remotePath;
        private readonly ComboBox _credentialMode;
        private readonly ComboBox _color;
        private readonly ComboBox _texture;

        public SubjectEditorForm(UiPalette palette, float dpiScale, UiFontSet? fonts, Subject? existing = null)
        {
            _palette = palette;
            _dpiScale = dpiScale <= 0F ? 1F : dpiScale;
            _existing = existing;

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Text = existing == null ? "新增科目" : "编辑科目";
            AppIcon.ApplyTo(this);
            BackColor = palette.FormBack;
            ForeColor = palette.TitleText;
            _dialogFont = (fonts ?? UiFontSet.Default).Create(10F);
            Font = _dialogFont;

            // 宽度按"实际字体"量：自定义字体可能比微软雅黑宽很多，固定宽度会把下拉框/按钮里的字裁掉。
            var maxContentWidth = MaxContentWidth();
            var requiredWidth = Math.Max(MeasureLabelWidths(), MeasureControlWidths());
            _contentWidth = UiTextMetrics.FitContentWidth(S(FieldWidth), requiredWidth, maxContentWidth);
            _clientWidth = Math.Max(S(DialogWidth), S(18) + _contentWidth + S(38));

            // 先给一个临时尺寸，用来量出标题栏/边框占多少，再按内容算最终高度。
            ClientSize = new Size(_clientWidth, S(400));
            MinimumSize = new Size(_clientWidth + S(16), S(320));

            var content = new Panel
            {
                BackColor = palette.FormBack,
                AutoScroll = true,
                Location = Point.Empty
            };

            // 行距不写死：每一行都按"标签/控件的实际高度"往下排。
            // 换了大行高的自定义字体后，固定行距会把下一行压上来（现场就是标签被裁、输入框盖住标签）。
            var y = S(12);
            _id = AddField(content, "标识（英文/数字，用于日志与本地目录名）", ref y, existing?.Id ?? "s" + DateTime.Now.ToString("yyyyMMddHHmmss"));
            _name = AddField(content, "科目名称（显示在卡片上）", ref y, existing?.Name ?? "");
            _host = AddField(content, "FTP 主机", ref y, existing?.Host ?? "ftp.example.com");

            // 同一行的两个字段：标签各给左边距，控件放在"两个标签里最矮的那个"下面。
            var portLabel = MakeLabel("端口", y);
            var credentialLabel = MakeLabel("凭据方式", y, S(132));
            content.Controls.Add(portLabel);
            content.Controls.Add(credentialLabel);

            var pairTop = Math.Max(portLabel.Bottom, credentialLabel.Bottom) + S(LabelGap);
            _port = new NumericUpDown
            {
                Left = S(18),
                Top = pairTop,
                Width = Math.Max(S(90), UiTextMetrics.FitControlWidth(_dialogFont, S(90), S(30), "65535")),
                Minimum = 1,
                Maximum = 65535,
                Value = Math.Max(1, Math.Min(65535, existing?.Port ?? 21)),
                BackColor = _palette.CardBack,
                ForeColor = _palette.TitleText,
                BorderStyle = BorderStyle.FixedSingle
            };
            _credentialMode = new ComboBox
            {
                Left = S(132),
                Top = pairTop,
                Width = Math.Max(S(200), UiTextMetrics.FitControlWidth(_dialogFont, S(200), S(52), "prompt")),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = _palette.CardBack,
                ForeColor = _palette.TitleText
            };
            _credentialMode.Items.AddRange(new object[] { "inline", "prompt" });
            _credentialMode.SelectedItem = string.Equals(existing?.CredentialMode, "prompt", StringComparison.OrdinalIgnoreCase)
                ? "prompt"
                : "inline";
            content.Controls.Add(_port);
            content.Controls.Add(_credentialMode);
            y = Math.Max(_port.Bottom, _credentialMode.Bottom) + S(RowGap);

            _user = AddField(content, "账号", ref y, existing?.User ?? "");
            _password = AddField(content, "密码（明文保存在 subjects.json，与现状一致）", ref y, existing?.Password ?? "");
            _remotePath = AddField(content, "远端路径（留空 = 站点根目录）", ref y, existing?.RemotePath ?? "/");

            var colorLabel = MakeLabel("强调色（左侧色条 + 极淡同色底；留空 = 跟随主题）", y);
            var textureLabel = MakeLabel("底纹", y, S(236));
            content.Controls.Add(colorLabel);
            content.Controls.Add(textureLabel);

            var styleTop = Math.Max(colorLabel.Bottom, textureLabel.Bottom) + S(LabelGap);
            _color = new ComboBox
            {
                Left = S(18),
                Top = styleTop,
                Width = S(200),
                DropDownStyle = ComboBoxStyle.DropDown,
                BackColor = _palette.CardBack,
                ForeColor = _palette.TitleText
            };
            _color.Items.AddRange(new object[] { "", "红", "橙", "黄", "绿", "青", "蓝", "紫", "粉", "棕", "灰" });
            _color.Text = existing?.ColorHex ?? "";
            _texture = new ComboBox
            {
                Left = S(236),
                Top = styleTop,
                // 底纹下拉一直撑到内容区右边缘：宽字体下"gradient（渐变）"也放得下。
                Width = Math.Max(
                    Math.Max(S(176), _contentWidth - S(236)),
                    UiTextMetrics.FitControlWidth(_dialogFont, S(176), S(52), "gradient（渐变）")),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = _palette.CardBack,
                ForeColor = _palette.TitleText
            };
            _texture.Items.AddRange(new object[] { "无", "stripe（斜纹）", "dots（点阵）", "grid（网格）", "gradient（渐变）" });
            _texture.SelectedIndex = TextureToIndex(existing?.Texture);
            content.Controls.Add(_color);
            content.Controls.Add(_texture);
            y = Math.Max(_color.Bottom, _texture.Bottom) + S(RowGap);

            var note = new Label
            {
                Left = S(18),
                Top = y,
                AutoSize = true,
                MaximumSize = new Size(_contentWidth, 0),
                ForeColor = _palette.SubText,
                BackColor = _palette.FormBack,
                Text = "保存后会整份校验通过才写回 subjects.json；写回前自动备份为 .bak。"
            };
            content.Controls.Add(note);

            var okButton = new Win11Button
            {
                Text = "保存",
                Width = UiTextMetrics.FitControlWidth(_dialogFont, S(90), S(26), "保存"),
                Height = S(32),
                Palette = palette,
                DpiScale = _dpiScale
            };
            var cancelButton = new Win11Button
            {
                Text = "取消",
                Width = UiTextMetrics.FitControlWidth(_dialogFont, S(90), S(26), "取消"),
                Height = S(32),
                Palette = palette,
                DpiScale = _dpiScale,
                DialogResult = DialogResult.Cancel
            };
            okButton.Click += (_, _) => TryAccept();

            Controls.Add(content);
            Controls.Add(okButton);
            Controls.Add(cancelButton);
            AcceptButton = okButton;
            CancelButton = cancelButton;

            // 高度 = 内容 + 按钮栏；再夹到屏幕可用区（内容超高时内容区自己滚，按钮不动）。
            var contentHeight = note.Bottom + S(12);
            var desiredHeight = contentHeight + S(ButtonBarHeight) + S(8);
            ClientSize = new Size(_clientWidth, Math.Min(desiredHeight, MaxClientHeight()));

            LayoutChrome(content, okButton, cancelButton);
            Resize += (_, _) => LayoutChrome(content, okButton, cancelButton);
        }

        /// <summary>内容区最大宽度：屏幕可用区宽度的九成（留出边距/滚动条），防止宽字体把窗口撑出屏幕。</summary>
        private int MaxContentWidth()
        {
            var work = Screen.PrimaryScreen?.WorkingArea.Width ?? 1280;
            return Math.Max(S(260), work - S(120));
        }

        /// <summary>按当前字体量出"最长的标签"需要多宽（标签本身允许换行，这里只是尽量少换行）。</summary>
        private int MeasureLabelWidths()
        {
            var widest = UiTextMetrics.WidestOf(
                _dialogFont,
                "标识（英文/数字，用于日志与本地目录名）",
                "科目名称（显示在卡片上）",
                "密码（明文保存在 subjects.json，与现状一致）",
                "远端路径（留空 = 站点根目录）",
                "强调色（左侧色条 + 极淡同色底；留空 = 跟随主题）");
            return widest + S(24);
        }

        /// <summary>按当前字体量出下拉框需要多宽（最长选项 + 箭头/内边距），按它所在的列左边界算总宽。</summary>
        private int MeasureControlWidths()
        {
            var textureNeed = UiTextMetrics.WidestOf(
                _dialogFont,
                "无",
                "stripe（斜纹）",
                "dots（点阵）",
                "grid（网格）",
                "gradient（渐变）") + S(52);
            var credentialNeed = UiTextMetrics.WidestOf(_dialogFont, "inline", "prompt") + S(52);
            return Math.Max(S(236) + textureNeed, S(132) + credentialNeed);
        }

        /// <summary>通过校验后的科目标（只在 DialogResult=OK 时有效）。</summary>
        public Subject Result { get; private set; } = new Subject();

        /// <summary>客户区最多能有多高（扣掉标题栏/边框与一点边距，保证窗口能完整显示）。</summary>
        private int MaxClientHeight()
        {
            var work = Screen.PrimaryScreen?.WorkingArea.Height ?? 1080;
            var nonClient = Height - ClientSize.Height;
            return Math.Max(S(260), work - nonClient - S(24));
        }

        /// <summary>内容面板占满按钮栏以上的区域，两个按钮贴右下（尺寸随窗口变）。</summary>
        private void LayoutChrome(Panel content, Win11Button ok, Win11Button cancel)
        {
            var barHeight = S(ButtonBarHeight);
            var clientWidth = ClientSize.Width;
            var clientHeight = ClientSize.Height;

            content.Bounds = new Rectangle(0, 0, clientWidth, Math.Max(S(120), clientHeight - barHeight));

            var buttonTop = Math.Max(content.Bottom + S(10), clientHeight - barHeight + S(10));
            var rightMargin = S(30);
            cancel.Left = clientWidth - rightMargin - cancel.Width;
            ok.Left = cancel.Left - S(10) - ok.Width;
            ok.Top = buttonTop;
            cancel.Top = buttonTop;
        }

        private void TryAccept()
        {
            var result = new Subject
            {
                Id = (_id.Text ?? "").Trim(),
                Name = (_name.Text ?? "").Trim(),
                Host = (_host.Text ?? "").Trim(),
                Port = (int)_port.Value,
                User = (_user.Text ?? "").Trim(),
                Password = _password.Text ?? "",
                RemotePath = (_remotePath.Text ?? "").Trim(),
                CredentialMode = (string)(_credentialMode.SelectedItem ?? "inline"),
                ColorHex = (_color.Text ?? "").Trim(),
                Texture = IndexToTexture(_texture.SelectedIndex),
                LastSyncAt = _existing?.LastSyncAt ?? ""
            };

            if (result.Id.Length == 0)
            {
                Warn("请填写标识（英文/数字）。");
                return;
            }

            if (result.Name.Length == 0)
            {
                Warn("请填写科目名称。");
                return;
            }

            if (result.Host.Length == 0)
            {
                Warn("请填写 FTP 主机。");
                return;
            }

            if (!SubjectStyles.TryNormalizeColor(result.ColorHex, out var color))
            {
                Warn("颜色写法不正确。可以写 #RRGGBB、#ABC，或 红/蓝/绿 这类色名。");
                return;
            }

            result.ColorHex = color;

            Result = result;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void Warn(string message)
        {
            MessageBox.Show(this, message, "请检查填写内容", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private static int TextureToIndex(string? texture)
        {
            switch ((texture ?? "").Trim().ToLowerInvariant())
            {
                case "stripe":
                    return 1;
                case "dots":
                    return 2;
                case "grid":
                    return 3;
                case "gradient":
                    return 4;
                default:
                    return 0;
            }
        }

        private static string? IndexToTexture(int index)
        {
            switch (index)
            {
                case 1:
                    return "stripe";
                case 2:
                    return "dots";
                case 3:
                    return "grid";
                case 4:
                    return "gradient";
                default:
                    return null;
            }
        }

        private TextBox AddField(Control parent, string label, ref int y, string initial)
        {
            var labelControl = MakeLabel(label, y);
            parent.Controls.Add(labelControl);
            y = labelControl.Bottom + S(LabelGap);

            var box = new TextBox
            {
                Left = S(18),
                Top = y,
                Width = _contentWidth,
                Text = initial,
                BackColor = _palette.CardBack,
                ForeColor = _palette.TitleText,
                BorderStyle = BorderStyle.FixedSingle
            };
            parent.Controls.Add(box);
            y = box.Bottom + S(RowGap);
            return box;
        }

        private Label MakeLabel(string text, int top, int? left = null)
        {
            // AutoSize + 宽度上限：Label 默认高度是硬编码 23px，高 DPI 下字体更高会把文字裁掉；
            // 让它跟着字体长高、宽度到边自动换行。
            return new Label
            {
                Text = text,
                Left = left ?? S(18),
                Top = top,
                AutoSize = true,
                MaximumSize = new Size(_contentWidth, 0),
                ForeColor = _palette.SubText,
                BackColor = _palette.FormBack
            };
        }

        private int S(int logicalPixels)
        {
            return MainForm.ScaleFor(logicalPixels, _dpiScale);
        }
    }
}
