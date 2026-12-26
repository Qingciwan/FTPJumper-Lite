# RE-FTPJumper Lite 课堂资料助手（liteEdition）

> 当前发行版：**RE-FTPJumper Lite 0.1.2-rc3**，可执行文件 `RE-FTPJumperLite.exe`。

**lite 版**：把每个科目的 FTP 资料**直接交给 Windows 文件资源管理器打开**（写死 explorer.exe，不走系统 ftp 关联），
不下载、不缓存、不做增量比对。免安装单 exe，运行环境 Windows 11（24H2 验证目标）+ .NET Framework 4.8（系统自带）。

> 工作方式：只拼一个 `ftp://` 网址交给文件资源管理器（**秒开、零磁盘占用**，不怕一体机的冰点还原）；
> 代价是**不产生本地副本**——需要离线使用时，请先把资料下载到本地。

---

## 1. 教师使用说明

1. 双击 `RE-FTPJumperLite.exe` 启动，出现科目按钮列表（单列列表，含高分屏适配）。
2. 单击某个科目 → 程序立刻拼出该科目的 `ftp://` 网址并交给**文件资源管理器**打开，
   直接浏览远端目录，不产生任何本地副本。
3. 修改配置：点底部「打开配置目录」→ 用记事本编辑 `subjects.json` → 保存 → 回程序点「刷新配置」。
   （也可以不碰 JSON：右上角「＋」新增科目、在某科上**右键** → 编辑 / 删除；设置窗口里能改主题、字号、界面字体与启动位置。）

状态栏会显示本次打开的脱敏网址（密码显示为 `***`）。

> 习惯双击也没关系：双击只算一次打开，不会开出两个资源管理器窗口；1 秒内重复点同一个科目也只打开一次。

### subjects.json 说明

```jsonc
{
  "version": 2,                                   // 勿改
  "subjects": [
    {
      "id": "yuwen-2026",       // 唯一标识（字母/数字/-/_）
      "name": "语文",           // 界面显示的科目名
      "host": "ftp.example.com",// 主机或 IP，不要带 ftp://
      "port": 21,               // FTP 端口；21 时网址里会省略
      "user": "yuwen",          // 该科目的用户名
      "password": "123456",     // 该科目的密码（明文）
      "remotePath": "/pub/yuwen", // 远端目录；留空/省略/空串 = 站点根目录 /；非空必须以 / 开头且不含 ..
      "credentialMode": "inline", // inline=账号密码写进网址（默认）；prompt=网址不带凭据，由资源管理器询问
      "lastSyncAt": ""          // 最近打开时间（程序自动写回，可留空）
    }
  ]
}
```

要点：

- 添加 / 修改 / 删除科目，两条路都行：
  - **用界面**：右上角「＋」新增；在某个科目上**右键** → 「编辑此科目…」/「删除此科目…」。保存前会整份校验，
    通过才原子写回本文件（写回前留一份 `subjects.json.bak`）。
  - **直接改本文件**：整段复制一个 `{...}` 并修改；删除就是删掉对应条目。改完回程序点「刷新配置」。
- `remotePath`：**可以留空**（写成 `""`、只写空格、或整段省略该字段），三种都等价于 **FTP 站点根目录 `/`**，
  网址就是 `ftp://账号:密码@主机[:端口]/`；若服务器把账号限制在家目录，看到的即为该账号的家目录。
  非空时必须是绝对路径（以 `/` 开头，如 `/pub/语文`），且不允许 `..`——写成 `pub/yuwen` 会在「刷新配置」时被拒。
- **旧的 `subjects.json` 可以直接沿用**：`localDir / passive / encoding / timeoutSec / syncMode` 这些历史字段
  不再使用（保留不报错，程序写回「最近打开时间」时会被自然去掉）。
- `credentialMode`：
  - `inline`（默认）：网址形如 `ftp://user:password@host/path/`，**一次点击直达**；
    代价是密码会明文出现在资源管理器地址栏，并可能进入地址栏历史。
  - `prompt`：网址形如 `ftp://host/path/`，不携带任何凭据，由资源管理器弹窗询问账号密码；更安全但每次要多输一次。
- 数据位置：默认放在**应用文件夹**下（`logs` 为运行日志）；应用文件夹不可写时自动回退 `%LOCALAPPDATA%\FtpJumperLite\data`。

---

## 2. 打开行为与已知边界（重要）

**程序不做任何 FTP 协议实现**，只是拼网址并**写死用文件资源管理器打开**：

1. `explorer.exe "ftp://…"` —— 把网址作为命令行参数交给资源管理器，
   由资源管理器**自己的 FTP 命名空间**（Microsoft FTP Folder，`{63da6ec0-2e98-11cf-8d82-444553540000}`）接管，**绕开系统 ftp 协议关联**；
2. 万一 explorer.exe 拉不起来，才退回 `ShellExecute(网址)`；
3. 两者都失败时，弹窗给出可手动粘贴的**脱敏**网址（明文需要自己看配置）。

> 为什么写死 explorer：ftp 是 URL 协议关联
> （`HKCU\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\ftp`），常被第三方浏览器抢走。
> 而 `explorer.exe "ftp://user:pass@host:port/path/"` 能稳定打开资源管理器并列出远端目录，
> 因此不再依赖系统关联，也就不必在每台一体机上改默认应用。

实测证据（本地测试 FTP 服务器 + 真实资源管理器）：
资源管理器新开窗口、地址栏显示主机名，窗口内正常列出远端文件与中文目录；
服务器端可见命令序列 `USER / PASS / OPTS / SYST / SITE / PWD / NOOP / CWD / TYPE / PASV / LIST`。

仍需知道的边界：

- **密码在网址里**（`credentialMode=inline`）：地址栏可见，且可能留在地址栏下拉历史里。
  不想暴露就改成 `prompt`。程序自身的日志与状态栏一律脱敏（`***`），绝不打印明文密码。
- **中文密码/用户名依赖系统的百分号解码**：非 ASCII 凭据会被编码成 `%E4%B8%AD` 这类形式，
  资源管理器能否正确还原取决于系统实现；若某科目始终登录失败，建议改用 `prompt` 模式手输。
- **网址里的中文路径与空格按原样保留**（不编码），这样在资源管理器里显示更自然；
  `% ? # : " < > \ | *` 等字符会被转义。
- **资源管理器会用 LIST**（而不是 MLSD），并且会额外发 `SITE`/`NOOP`/`CWD` 等命令；
  只支持 MLSD 的服务器可能不兼容。
- 本程序**不下载任何文件**：远端断网、或需要离线使用时，请先把资料下载到本地。

---

## 3. 界面与高分屏（2K@200% / 本机 175%）

### 尺寸与字号

- 界面是单列科目**卡片**列表（默认最多 10 行，由自绘控件 `SubjectListControl` 绘制）：**默认窗口更高**——高度取满屏幕可用高度
  （留 40 逻辑像素），宽度按高度约 **0.58** 取，并夹在 **430~620** 逻辑像素之间。
- **科目名居中**：每张卡片两行文本（科目名 + 主机·远端路径）水平且垂直居中，左侧一条强调色色条，可选底纹。
- **所有尺寸常量都是“96 DPI 逻辑像素”**，使用前一律经 `Scale()` 按当前 DPI 换算。字号是“点”（随 DPI 放大），
  常量若不同步放大就会出现“字变大了、行高没变”，布局必错。
- **字号按真实测量选取**：在 **12~15pt** 之间按 0.5pt 递减试算，直到两行加粗中文真正放得下；
  另留 8 逻辑像素安全余量（卡片的文字区在 `Padding` 之外还有内缩，卡边界会把第二行裁掉）。

### 科目列表是自绘控件（`SubjectListControl`）

早期版本用 `TableLayoutPanel` + 每行一个 `Button`，高 DPI 下会自行重排（行被拉高/压扁、首行被 AutoScroll 滚出去）。
现在整块列表由 `SubjectListControl` 自己画，**没有子控件、没有 AutoScroll**：

- 行高在 **64~152** 逻辑像素之间（默认 92，最多 10 行）；放得下就均分可用高度，**不产生滚动范围**；
  放不下时按内容下限（两行文本 + 卡片内边距 + 安全余量）滚动，右侧一条 6px 的自绘滚动条（可拖动，也支持滚轮）。
- 行高随 DPI 与全局字号（`fontScale`）缩放；**字号按行高实测选取**（12~15pt），随行高单调不减；
  任何行高下两行中文都不被裁切（放不下时按像素宽度加省略号）。
- 键盘：↑↓ / Home / End / PageUp / PageDown / Enter / Space；**右键**：编辑 / 删除 / 新增科目 / 打开配置目录。
- 回归测试守着：10 行放得下时不得有滚动条、首行不得被裁；内容超出时可滚到底、当前行会被夹在有效范围。

### 实测环境与结论

| 项 | 值 |
|---|---|
| 分辨率 / 缩放 | 1920×1080 / **175%**（`GetDpiForSystem()=168`） |
| 感知进程看到的桌面 | 1920×1080，可用区 1920×1010 |
| 非感知进程看到的桌面 | 1097×617（被虚拟化，**测不到真实问题**） |

> 这张表是 0.1.x 早期在 175% 教室一体机上的实测记录；窗口的具体尺寸后来调整过，以上面「尺寸与字号」为准。

两个踩过的坑，改代码前务必知道：

- **不要在 `App.config` 里加 `DpiAwareness=PerMonitorV2`**：本程序的感知由 `app.manifest` 负责，
  两者同时存在时实测进程会退化成“非感知”（窗口被虚拟化成 96 DPI 尺寸、布局全错）。详见 `App.config` 里的注释。
- **WinForms 4.8 会把 `Control.DeviceDpi` 固定报成 96**（未启用其内置 PerMonitorV2 模式时），
  所以 `MainForm.CurrentDpiScale()` 会再兜一层 `GetDpiForWindow` / `Graphics.DpiX` 拿真实 DPI；
  程序启动时会往日志写一行 `显示环境：… 系统DPI=…` 和 `DPI：scale=…`，现场排障先看这两行。
- 挂 DPI 校正的入口必须在**构造函数跑完之后**（`OnLoad` 且带 `_layoutReady` 守卫）：
  窗体句柄可能在构造期间就被创建，那时字段还是 null，直接缩放会 `NullReferenceException`。

最小窗口 470×520（逻辑）：再窄底部三个按钮就会被裁到窗口外；字号调大时最小宽度会自动加宽，保证三个按钮都完整。

### 个性化：主题 / 字号 / 每科颜色

界面右上角有一个**齿轮**，打开设置窗口可以改「主题」「全局字号」与「界面字体」；改完立即生效，不需要重启。
这些设置存放在与 `subjects.json` 同目录的 **`settings.json`** 里，也可以直接用记事本改——
保存后程序会自动重新加载（外部编辑也会生效，不必重启）。

```json
{
  "version": 1,
  "theme": "system",        // system 跟随系统 | light | dark | custom
  "fontScale": 100,         // 60~200，global 字号（科目区 + 底部按钮一起缩放）
  "fontFamily": "",         // 可选：已安装的字体名（留空 = 微软雅黑 UI）
  "fontFile": "",           // 可选：字体文件（未安装的字体用这个），相对本文件或 exe 目录
  "acrylic": false,         // 可选：主窗体毛玻璃（亚克力）；仅深色系主题生效（Win10 1803+）
  "palette": {
    "light":  { },          // 跟随系统 / 浅色时生效：覆盖内置浅色（颜色写成 "#RRGGBB" 或色名）
    "dark":   { },          // 跟随系统 / 深色时生效：覆盖内置深色
    "custom": { }           // 只属于「自定义调色板」模式（theme=custom），浅色/深色/跟随系统不读它
  },
  "window": {
    "placement": "center",  // center 主屏居中（默认）| remember 记住上次位置 | manual 用 x/y
    "x": 0, "y": 0,         // 逻辑像素；manual 时生效，remember 时程序自动写回
    "rememberSize": false,  // remember 时是否连窗口大小一起记住
    "width": 0, "height": 0 // 记住的宽高（逻辑像素；rememberSize=true 时才用）
  }
}
```

- **调色板的键**：`formBack`（页面底色）、`cardBack`、`cardBorder`、`cardHover`、`cardPressed`、
  `titleText`、`subText`、`accent`、`scrollThumb`、`scrollThumbHover`、`hintText`。
- **颜色写法**：`"#0078D4"`、`"#ABC"`（等价 `"#AABBCC"`），或中文/英文色名
  （红/橙/黄/绿/青/蓝/紫/粉/棕/灰、red/orange/…）。写错不会让程序打不开，只会在日志里留一行提示。
- **三套调色板各管各的模式**：`light` / `dark` 是对内置浅色 / 深色主题的局部覆盖（`system` 按系统深浅选其中一侧）；
  `custom` 只在设置窗口选了「自定义调色板（写在 palette.custom）」（即 `theme` 为 `custom`）时生效。
  选了浅色 / 深色 / 跟随系统后，`settings.json` 里即使还留着 `palette.custom` 也会被忽略，
  不会再拿它改主窗体背景或卡片颜色。
- **`custom` 只写一侧即可**：程序按“卡片底色是深还是浅”判断你写的是哪一侧，
  另一侧按语义角色推导（保留色相、换明度区间），并对正文做 ≥ 4.5:1 的对比度兜底。
  自定义调色板模式下仍跟随系统深浅色选用推导出的对应一侧。
- **深色覆盖范围**：主窗体、科目卡片、自绘滚动条、底栏按钮、状态栏，以及标题栏
  （`DwmSetWindowAttribute`，Win10 2004+/Win11；老系统自动跳过）。
  消息弹窗与 tooltip 仍是系统外观。
- **启动位置**（`window` 段）：`placement` 三选一 —— `center`（默认，主屏工作区居中）/ `remember`
  （关闭时把当前位置写回 `x`、`y`；`rememberSize=true` 时连 `width`/`height` 一起写回）/ `manual`（用给定的 `x`、`y`）。
  坐标是**逻辑像素**（175% 缩放下 100 = 屏幕上 175 物理像素），可以是负数（副屏在主屏左侧）。
  无论哪种模式，窗口都会被**夹进它所在屏幕的工作区**：坐标来自已拔掉的副屏、或窗口比屏幕还大，都会自动收回来。
  设置窗口里的「启动位置」也能改这三档和 x/y。
- **写坏了的 settings.json 不会让整份设置失效**：单个字段类型写错（例如把 `palette.custom` 写成了字符串）
  只跳过那一项，其余设置照常生效（日志里有提示）；语法坏到读不出来的文件会提示读取失败，
  但**不会**把界面重置成默认值，也**不会**改写文件。
- **亚克力毛玻璃**（`"acrylic": true`，或设置窗口里的「主窗体毛玻璃效果（亚克力）」）：
  主窗体的页面底色、科目卡片与底栏会透出背后被模糊的桌面 / 窗口。**只对深色系主题生效**
  （浅色主题会自动当成关闭，日志里有一行说明）；需要 Windows 10 1803 及以上，
  远程桌面会话或旧系统上会自动退回纯色界面，不影响使用。

### 单实例（同一份配置只开一个窗口）

- 同一**数据目录**（同一个 `subjects.json` 所在目录）只允许一个窗口。再双击一次 exe，
  只会把已有窗口**提到前台**，然后新进程自己退出 —— 日志里会写一行 `已有实例在运行（PID …，已切到前台），本次启动退出。`
- 用 `--cfg` 指向**不同**数据目录时仍可各开一个（方便调试）；`--selfcheck` / `--url` 不受这个限制，随时能跑。

### 界面字体（含未安装的字体）

- **`fontFile` 优先**：把 `.ttf/.otf/.ttc` 放在 `settings.json`（或 exe）旁边，写文件名即可，
  例如 `"fontFile": "Blueaka.ttf"`。程序用 `PrivateFontCollection` 私有加载，**不需要**先装进系统。
  也可以写绝对路径；设置窗口里的「选择字体文件…」会自动转成相对路径。
- **`fontFamily`**：只适用于**系统里已安装**的字体，写家族名（如 `"微软雅黑"`）。两项都写时以 `fontFile` 为准。
- 加载失败（文件不存在 / 格式损坏 / 家族名不存在）**不会影响启动**：自动回退到微软雅黑 UI，
  并在 `data\logs` 里留一行原因；界面上不会弹窗打扰。
- 字体文件**不嵌入 exe**：换机器部署时要把 `.ttf` 和 exe 一起拷过去。
- 右上角的「＋」与齿轮固定使用 `Segoe UI Symbol`（图标字形），不跟随界面字体。

每科的**强调色与底纹**写在 `subjects.json` 里（属于科目数据，不在 settings.json 中）：

```json
{ "id": "yuwen", "name": "语文", "host": "ftp.example.com", ..., "color": "红", "texture": "stripe" }
```

- `color`：左侧色条 + 极淡的同色底（10% 不透明混色；悬停 16%、按下 20%，所以文字始终看得清）。
  留空 = 跟随主题强调色。
- `texture`：`stripe`（斜纹）、`dots`（点阵）、`grid`（网格）、`gradient`（渐变），
  用该科颜色以很低的不透明度叠在卡片底色上；留空 = 无底纹。
- 两者写错都只会在日志里留一行提示，不会影响配置加载。

---

## 4. 目录结构

```
（仓库根目录 = 本项目根）
├─ FtpJumperLite.sln              # 解决方案（可整体拷贝本文件夹后独立编译）
├─ Directory.Build.props          # 编译约定（TreatWarningsAsErrors、nullable 等）
├─ subjects.json                  # 配置示例（随 exe 同目录，明文）
├─ settings.json                  # 外观/启动位置 的默认占位（主题、字号、字体、毛玻璃、调色板、window）
├─ LICENSE.txt                    # 许可协议（CC BY-NC-SA 4.0，含署名栏）
├─ THIRD-PARTY-NOTICES.txt        # 第三方组件声明（Newtonsoft.Json 等）
├─ build.ps1                      # 一键 restore + build + test + selfcheck
├─ publish.ps1                    # 打包到 release\ （教室一体机拷贝用）
├─ Report1.ico                    # 图标（Rainbow Edition；16/24/32/48/64/128/256 七帧；仓库自带，保证独立可编译）
├─ src/FtpJumperLite/
│   ├─ Program.cs                 # 入口：界面 / --selfcheck / --url；启动时把显示环境写入日志
│   ├─ App.config                 # 只放 supportedRuntime（**切勿**加 DpiAwareness，见第 3 节）
│   ├─ app.manifest               # DPI 感知（PerMonitorV2）+ Win10/11 兼容
│   ├─ Models/Subject.cs, AppConfig.cs, UiSettings.cs, SubjectStyles.cs
│   ├─ Services/
│   │   ├─ FtpUrlBuilder.cs       # ★ lite 核心：把科目配置拼成 ftp:// 网址
│   │   ├─ FtpUrlLauncher.cs      # ★ lite 核心：写死用 explorer.exe 打开，失败才退回系统处理器
│   │   ├─ ShellLauncher.cs       # 用指定程序打开网址（不经过 URL 协议关联）
│   │   ├─ FtpUrlDiagnostics.cs   # --url 诊断（默认只打印脱敏网址）
│   │   ├─ ConfigStore.cs         # subjects.json 读写/校验（含 TryAdd/TryUpdate/TryDeleteSubject）
│   │   ├─ SettingsStore.cs       # settings.json 读写（缺失=默认；坏字段跳过；原子写回 + .bak）
│   │   ├─ SingleInstance.cs      # 单实例互斥量 + 激活已有窗口
│   │   ├─ AppPaths.cs, AppLogger.cs, SelfCheck.cs
│   └─ Ui/
│       ├─ MainForm.cs            # 主窗体：单列列表、底部三按钮、窗口定位、设置热重载
│       ├─ SubjectListControl.cs  # 自绘科目列表（卡片/滚动条/键盘/右键）
│       ├─ SettingsForm.cs, SubjectEditorForm.cs, FontPickerForm.cs   # 设置 / 新增编辑科目 / 字体选择
│       ├─ UiFontSet.cs, UiTextMetrics.cs   # 界面字体（含未安装字体）/ 文字量测与对话框宽度自适应
│       ├─ UiPalette.cs, ThemeResolver.cs, ThemeDeriver.cs, ColorText.cs   # 主题解析与浅深推导
│       ├─ Win11Button.cs, WindowPlacement.cs, AppIcon.cs
├─ tests/FtpJumperLite.Tests/             # xUnit：网址拼装 / 配置 / 主题 / 字体 / 窗体布局 / 窗口位置 / 单实例
├─ tests/FtpJumperLite.TestFtpServer/     # 类库：MiniFtpServer（真实 TCP 的极简 FTP 服务端）
├─ tests/DpiProbe/                        # 可运行：DpiProbe.exe [aware]（报告真实分辨率/缩放/DPI 视角）
└─ tools/
    ├─ FtpLiteTestServer/                 # 可运行：FtpLiteTestServer.exe
    └─ UiShot/                            # 可运行：按尺寸渲染主窗体截图（自带 PerMonitorV2 清单）
```

### 布局相关工具

```powershell
# 报告本机显示环境：非感知视角 vs PerMonitorV2 感知视角（分辨率、可用区、系统 DPI、物理分辨率）
tests\DpiProbe\bin\Release\net48\DpiProbe.exe
tests\DpiProbe\bin\Release\net48\DpiProbe.exe aware

# 按指定尺寸渲染主窗体（宽高填 0 = 用默认尺寸，等价于“刚启动”）；--diag 打印每行几何；--print 用 PrintWindow 抓真实窗口
tools\UiShot\bin\Release\net48\UiShot.exe subjects.json 0 0 shot.png --diag
```

> 注意：`UiShot` 必须在**自带 PerMonitorV2 清单**的进程里跑才能看到真实高 DPI 布局（它已带 `app.manifest`）；
> 用 DPI 非感知的进程（如普通 PowerShell）渲染只会得到被虚拟化的 96 DPI 结果。

---

## 5. 开发与验证

```powershell
# 一键：还原 + 编译 + 测试 + 自检
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 打包到干净目录（教室一体机拷贝用）
powershell -ExecutionPolicy Bypass -File .\publish.ps1
```

- 本机无 .NET SDK 时，先从 https://aka.ms/dotnet/download 安装 .NET 8 SDK（x64）。
- `build.ps1` 用 `-p:UseSharedCompilation=false`，避免 csc 编译器服务器在受限环境里被取消（MSB5021）。
- 若 `.packages\` 存在，脚本会把 NuGet 包目录指向它，构建可离线/自包含（该目录不入库）。
- 图标：`Report1.ico`（Rainbow Edition；16/24/32/48/64/128/256 七帧）经 `<ApplicationIcon>` 嵌入 exe，
  并由 `Ui/AppIcon.ApplyTo(窗体)` 赋给**主窗体与三个对话框**（设置 / 新增科目 / 字体选择器），
  保证资源管理器、标题栏、任务栏与 Alt+Tab 显示一致
  （主程序 `RE-FTPJumperLite.exe` 与本地测试服务器 `FtpLiteTestServer.exe` 都已应用）。
  - WinForms 的 `Form` 不设 `Icon` 时用的是**系统通用图标**（不是 exe 的图标），所以每个对话框都要显式套一次。
  - `AppIcon` 用 Win32 `PrivateExtractIcons` 取**最大的一帧（256）**再交给系统缩放：
    `Icon.ExtractAssociatedIcon` 只能拿到 32×32，在 2K@200% 下标题栏/任务栏会发虚；
    而 `new Icon(exe路径, 宽, 高)` 对 exe **一律抛异常**（只对 .ico 有效），
    且 .NET 的 `Icon` 读不了 Vista 之后 PNG 压缩的 256×256 帧（`PrivateExtractIcons` 可以）。
- 源码文件（`.csproj` / `.props`）一律保存为**带 BOM 的 UTF-8**，否则 MSBuild 会按系统代码页读取，
  导致 `AssemblyTitle` 里的中文变成乱码。

### 命令行

```powershell
RE-FTPJumperLite.exe --selfcheck [--cfg 路径]                  # 只读配置、不联网、不打印明文密码
RE-FTPJumperLite.exe --url [科目id或名称] [--show-password] [--open] [--cfg 路径]
```

`--url` 打印该科目将打开的完整字段（主机/端口/用户名/远端路径/凭据方式）与网址：
默认脱敏（`ftp://user:***@host/path/`），加 `--show-password` 才打印明文，加 `--open` 直接用文件资源管理器打开。
退出码：`0` 通过；`2` 打开/网址问题；`3` 配置或参数问题（`--selfcheck` 的 `2` 表示配置解析/校验失败、`3` 表示用法错误）。

### 本地测试环境（没有真实 FTP 服务时）

```powershell
# 默认端口 2121、账号 class / 123456，根目录为 exe 同级 root\（首次启动自动生成中文示例资料）
.\tools\FtpLiteTestServer\bin\Release\net48\FtpLiteTestServer.exe
# 常用参数
.\FtpLiteTestServer.exe --port 21219 --root D:\ftp-test --user demo --password 123456
.\FtpLiteTestServer.exe --no-mlsd --list-mode dos   # 只提供 LIST / DOS 列表
.\FtpLiteTestServer.exe --gbk                       # 模拟不认 OPTS UTF8 的老服务器
```

启动后按屏幕提示把示例科目粘进 `subjects.json`（`host` 填 `127.0.0.1`，端口与之一致），
回程序点「刷新配置」，再单击该科目即可验证「拼网址 → 交给系统 → 浏览远端」。

### 测试覆盖（141 项全绿）

（`*.cs` 里 `[Fact]/[Theory]` 共 106 个（96 Fact + 10 Theory）；`Theory` 展开后为 141 个用例。）

- **网址拼装**（`FtpUrlBuilderTests`）：默认端口省略、非默认端口、中文/空格路径、`..`/冗余斜杠归一化、
  特殊字符与中文密码转义、IPv6 方括号（含已带括号/括号不匹配）、`prompt` 模式不带凭据、匿名账号、
  脱敏只隐藏密码、非法主机报错、生成结果能被 `System.Uri` 解析回来、空网址被启动器拒绝、
  `remotePath` 留空/纯空格/省略/`/` 都等价于站点根目录。
- **端到端**（`FtpUrlIntegrationTests`）：起真实 TCP 的 MiniFtpServer，用 `System.Uri` 解析程序拼出的网址，
  拿其中的主机/端口/凭据/路径完成 `USER/PASS/PASV/MLSD`，并断言列出的中文文件名正确。
- **配置**（`ConfigStoreTests`）：缺失文件自动建示例、非法 JSON/缺字段/重复 id/非法 host/非法 credentialMode/
  非法 remotePath 的中文报错、含历史字段（localDir/passive/encoding/timeoutSec/syncMode）的旧配置可直接加载、
  写回保留明文密码并丢弃无用字段、新增/修改/删除科目（`TryAddSubject` / `TryUpdateSubject` / `TryDeleteSubject`，
  删光会被拦）。
- **窗体布局**（`MainFormLayoutTests`，STA 线程真实建窗体）：底部三个按钮与 10 行是否放得下、行高随 DPI 与字号、
  放得下时不得有滚动条且首行不得被裁、滚动/命中测试、空列表安全、双击只激活一次、1 秒内重复打开去重、
  启动配置坏掉不阻塞构造、头部「＋」/齿轮的配色与字号缩放、**右键菜单关闭后不被释放且复用同一实例**、
  构建产物的版本号与产品名、图标能取到 ≥48px 的大帧。
- **个性化**（`ThemeTests`）：颜色/纹理写法规范化与拒绝规则、主题推导（浅→深/深→浅都在各自明度区间、
  强调色保留色相、正文对比度 ≥ 4.5:1）、主题模式选择（system/light/dark/custom）、`settings.json` 往返与坏值收敛、
  **坏 palette 只跳过该字段**、**语法坏掉的文件仍报错**、`subjects.json` 外观字段写错时「置空但不影响加载」、
  深色自定义未写的键取深色默认值、**`palette.custom` 只在 `theme: "custom"` 时生效**（`light`/`dark`/`system`
  只叠加同侧的 `palette.light`/`palette.dark`）、算出来的 `IsEmpty` 不会被写回 `settings.json`。
- **亚克力毛玻璃**（`AcrylicTests`）：`0xAABBGGRR` 颜色打包、`acrylic` 默认 false 且 `settings.json` 往返、
  无效窗口句柄被拒绝、`GlassBackdrop` 切换列表底色并跟随调色板、
  **按钮的毛玻璃模式在圆角外留 alpha=0**（透出玻璃）而圆角内仍是不透明填充。
- **界面字体**（`UiFontTests`）：私有字体加载/回退、相对路径解析、settings 往返、主窗体应用字体与热重载、
  两个小窗口的标签随字体长高不裁字、行距按实际标签高度、自定义字体下的控件宽度、
  `ValidateFontFile`（真实字体/.ttc 放行、垃圾/截断拒绝）、字体选择器（只列字体、确定按钮可用状态）、
  科目区在只换字体家族时也会重建字体。
- **窗口位置与单实例**（`WindowPlacementTests`）：center / remember / manual、副屏、夹紧到工作区、DPI 换算、
  超大窗口缩小、remember 无坐标退回居中、`window` 段往返与 Normalize、互斥量同名互斥/不同目录可并存/释放后可再取。
- **布局核对工具**：`tools\UiShot\UiShot.exe <配置> <宽> <高> <输出.png>` 可按任意尺寸渲染主窗体截图
  （本机 DPI 改不了时，用 2K@200% 的逻辑尺寸 697×680 渲染即可核对）。

> 已实测确认：`explorer.exe "ftp://class:123456@127.0.0.1:2121/"` 打开资源管理器并列出远端中文目录，
> 服务器端可见完整命令序列（详见第 2 节）。
> 仍建议在真机上确认：中文密码的 `%XX` 解码、以及远端服务器对资源管理器并发连接的容忍度。

---

## 6. 许可与合规

- 本作品采用 **CC BY-NC-SA 4.0**（署名—非商业性使用—相同方式共享）许可，详见 `LICENSE.txt`。
- 随程序分发的第三方组件与许可：见 `THIRD-PARTY-NOTICES.txt`（当前只有 `Newtonsoft.Json`，MIT）。
- 程序**不分发** .NET Framework 运行时；要求系统已启用 .NET Framework 4.8。
- 凭据：所有账号密码以**明文**存放在 `subjects.json`，这是需求本身的要求。发布/外发前请把 `subjects.json`
  换成占位模板（`publish.ps1` 默认就是这么做的：它会把目标目录里的真实配置移到 `_private\` 再放模板，两者都不入库）。
- 日志：程序只记录非敏感信息（主机、脱敏后的网址），**不写密码**；日志位于数据目录的 `logs\`，不随发布外发。
