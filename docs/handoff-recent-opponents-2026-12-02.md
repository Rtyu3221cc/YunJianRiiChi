# 云间日麻 · 最近对战玩家交接

2026-12-02 23:34 东京时间。工作分支为 `main`，基线为 `8b13658a`，继续使用 R17 工作区。

大厅底栏「友人」打开「好友」页。列表最多 120 人，按最近对战时间排序，提供查看、备注和二次确认删除。友人卡与本人页共用立绘、段位、六种场别组合、精选和牌、风格、高光及走势。列表显示本机备注，友人卡显示本人昵称。

## 实现与改动文件

| 文件 | 改动 |
| --- | --- |
| `app/src/main/assets/engine.js`、`unity/Assets/Plugins/Android/riichi-host.androidlib/assets/engine.js` | 清洗公开名片、记录同桌真人、冻结终局名片和处理确认。两份 SHA-256 均为 `79c4c62229950b81d1bc375cbfb9b4b1d71975288f3440a7829b2cdf57de138a`。 |
| `unity/Assets/Scripts/RoomProtocol.cs`、`RiichiClient.cs`、`RiichiClient.Session.cs` | 接入请求序列化、终局落盘和下次请求确认。恢复会话后经 `profile` 补报。 |
| `unity/Assets/Scripts/RecentOpponents.cs` 及 `.meta` | 公开名片 DTO、记录去重、对战次数、持久化和备注校验。 |
| `unity/Assets/Scripts/LobbyController.cs`、`LobbyController.PlayerInfo.cs`、`LobbyController.RecentOpponents.cs` 及新增脚本的 `.meta` | 大厅路由、居中列表、共用信息卡、备注和删除弹窗。 |
| `unity/Assets/Scripts/NativePanel.cs` | 新增纹理九切片入口，供列表外框与备注分割线复用。 |
| `unity/Assets/Resources/Majsoul/RecentOpponents/` 及目录 `.meta` | 9 张本机 APK 原始 Sprite、各自的 `.meta` 和来源清单。 |
| `tests/recent-opponents.test.cjs`、`tests/RecentOpponentsReview.cs` | Node 协议回归和 Unity 隔离验证入口。 |
| `DEVELOPMENT.md`、本文件、`dist/previews/2026-12-02-recent-opponents/README.md` | 当前状态、验证证据和预览复现。 |

## 协议和数据

- 复用 `PlayerRecordData.playerId` 的九位 ID。客户端经 `create`、`join` 和 `profile` 上报名片。主机以座位姓名及对战中的雀士、皮肤和头像框为准。名片每张最多 6 KiB，至多六种场别，每种最多 50 个名次。
- 每手发牌时记录实际同桌的真人。已退出但曾和接收者同桌开局的真人保留在该接收者名单。终局才接座、电脑、自身和未提供 ID 的旧客户端排除。断线后仍占座的人与主动离座分开处理。
- 名片只跟随有资格的接收者的终局结果。终局时间由主机冻结。收到后在独立的 `riichi.recentOpponents.v1` 保存，下一次请求通过 `audioRoom:matchSeq` 确认。确认按座位保存，主机重启后也生效。断线重连可补收仍保留在主机上的终局，主机进入下一整局后旧终局已随牌桌状态替换。
- 用每个房间的已处理终局序号去重。删除玩家只删列表条目，保留终局游标。同一个终局重复回包或客户端重启后重放时不会重新加入，未来与其再次完成对战后可重新加入。
- 名片内容以主机终局时已收到的最新上报为准。本场新增的累计战绩在下一次发布后可供后续对战采集。备注只存本机，允许清空，最多七个可见字符。`PreviewOnly` 使用独立内存记录。

## 原版素材与界面差异

已查看 `../video/1202/友人界面参考.mp4` 与 `../video/1202/友人信息查看.mp4`。列表行、弹窗和友人卡按钮坐标分别取自 APK 的 `UI_Friend.prefab`（3979）、`UI_ChangeRemark.prefab` 与 `UI_PlayerInfo.prefab`（3925）。九张新增素材来自 3980、4126、4256、3926、3951，资产名、包内路径、边框参数和 SHA-256 见来源清单。 [素材来源](../unity/Assets/Resources/Majsoul/RecentOpponents/source.json)

按定稿，列表以「最近对战 n/120」和相对对战时间代替原版好友名额、离线时间，主框水平居中。我的 ID、左侧页签和观战入口隐藏。原版参考视频没有非空备注示例，采用定稿指定的列表备注覆盖名称。友人卡保持项目现有信息页的数据范围，`!` 打开本机备注说明。走势快照只传名次，友人卡的趋势点使用普通标记。外观资源尚未下载时沿用项目默认替代资源。

## 验证结果

| 层级 | 实际结果 |
| --- | --- |
| Node | Node 24.21.0 执行 `node --test --test-isolation=none tests/*.test.cjs`，235 项通过，包含本轮 8 项。默认隔离启动子进程曾报 `spawn EPERM`，正式结果来自上述命令。日志在 `build/recent-opponents/node.log`。 |
| Python | 使用 Codex 运行时解释器执行 `-m unittest discover -s tests -p test_character_inputs.py`，14 项通过。 |
| C# | Unity 6000.6.4f1 配套 Roslyn 按暂存工程 Editor 的 Bee 响应文件编译 `Assembly-CSharp` 和 `Assembly-CSharp-Editor`，均退出 0。以实际 `RecentOpponents.cs` 配合内存 PlayerPrefs 和 JSON 替身运行 .NET 检查，23 项通过。日志在 `build/recent-opponents/managed-compile/`、`build/recent-opponents/managed-storage/run.log`。 |
| R17 | 对照暂存工程接手副本，点击门控、请求分类、外观队列及版本文件通过静态核验。编辑器中的添加电脑与装扮按钮像素回归待运行。静态结果在 `build/recent-opponents/r17-static.json`。 |
| 编辑器 | 正常命令行在 Package Manager IPC 处退出。使用 `-noUpm` 到达编辑器加载阶段后，授权服务连接超时。桌面控制工具的 Unity Hub 启动请求也被拒绝。没有到达 Play Mode，16:9、20:9 截图及短片待补。 |
| Android | 真机及双机联机未运行。 |

没有修改版本号、生成 APK、暂存、提交、推送或发布资源。原有 R17 修改及两份旧 APK 的删除状态保留。已同步本次验证需要的文件至 `build/phone-test-r24/stage/unity`。暂存工程的 Saber 覆盖保持 SHA-256 `d9932fd079cbc77c07b14308956b6d3fa34484f7b0b9addbc28086e9e97454e0`。

## Claude 审核与编辑器验证（2026-12-02 23:46 东京时间）

- 审核了引擎、协议、存储和界面改动，并做以下修改：
  - 「查看」放到原「观战」位置（x=1103.15），与「删除」相邻，不留空位。
  - 去掉友人卡上的「!」。原版这里是举报按钮，本机没有举报功能。同时删去 `remark-help` 弹窗和 `btn_report_new.png`（及 `.meta`、来源清单条目）。
  - 列表框内绘制黑色 72% 遮罩，对应原版框内的暗色（参考图采样约 rgb 28,26,32）。
  - 备注输入改动后清除「最多 7 个字」错误提示。
  - `tests/RecentOpponentsReview.cs`：`GameView.SendEvent` 的滚轮事件到不了游戏 OnGUI，改为直接设置 `friendScroll.Offset` 并检查夹取。NativeScroll 的真实滚轮与拖动已由 R9 验证。「!」检查改为确认友人卡没有举报按钮。
- 本机 Unity 6000.6.4f1 非 batchmode 打开暂存工程，运行 `YunJian.Riichi.Editor.RecentOpponentsReview.Run`：16:9（1600×900）与 20:9（`-recentWide`，1600×720）各 51 项通过，147 帧。截图、`report.json` 和由帧编码的 MP4（全部帧解码通过）在 `dist/previews/2026-12-02-recent-opponents/16x9/`、`20x9/`。原始输出在 `build/recent-opponents/16x9-final/`、`20x9-final/`。
- R17 回归 `RightStyleR17Review.Run`：首次因 8765 端口被本机 `tools/codex-viewer` 占用而在 80 项后中止；停用该查看器后重跑 16:9，193 项全部通过，添加电脑时装扮按钮 25 帧颜色摘要一致。证据在 `build/recent-opponents/r17-regression-2/`。20:9 的 R17 回归未重跑。
- Node 235 项、Python 14 项由 Claude 重跑通过。

## QA-R1（2026-12-03 00:25 东京时间）

- 四个画面的标题和按钮直接使用繁体 `fengyucumaokai`。备注说明、删除正文和友人卡统计使用 APK 繁体方正正中黑 `fzzzhongk.ttf`，昵称、对战时间、备注输入与占位使用原版 SimHei。三个字库与 `Majsoul_4.0.16_MC.apk` 导出的原始字节一致。对照原视频的「當前備註為：」及隐私提示比较了字形和字重，方正正中黑与视频最吻合。字库包内路径、Zip 条目索引、对象 ID 和 SHA-256 在 [来源清单](../unity/Assets/Resources/Majsoul/RecentOpponents/source.json)。
- `UI_Friend` 行头像按 `head/node` 的 154×154、`headframe` 的 220×220 和根节点 0.65 倍缩放绘制。头像使用 100.1×100.1，框使用 143×143 和带透明留白的完整图，去掉额外的 `Role/kuangbg`。默认框使用原资源的细边，已装备框显示本地可用的对应资源。7–29 天显示 `1星期前` 至 `4星期前`，30 天起按月，第二行保持「对战」。
- `UI_ChangeRemark` 输入与占位共用原模板 596.17×64 区域。输入样式从无背景的标签样式建立，保留当前值、清空和七字上限。按视频恢复「當前備註為：」、占位与隐私提示的繁体写法。友人卡章节标题与走势计数沿用视频的繁体写法。本人的信息页继续使用既有样式。
- `RecentOpponentsReview.cs` 采集四个画面在 Repaint 时提交给 IMGUI 的字符串和 Font，校验主要文案的字体身份并逐字运行 `Font.HasCharacter`。覆盖空与满列表、不同时间档、空与非空备注、错误提示、名次和走势计数、删除确认及无图片称号。也检查 14 个时间边界样本和 TextField 的八个样式状态。昵称和备注的存储继续接受原有 Unicode 输入。两款原生正文字库的覆盖有限，超出字库的自定义字符（例如部分表情）仍取决于运行平台的字体回退。

### 实测与图片对照

| 检查 | QA-R1 结果 |
| --- | --- |
| Node 与 Python | Node 24.21.0 执行 `node --test --test-isolation=none tests/*.test.cjs`，235 项通过。`python -m unittest discover -s tests -p test_character_inputs.py`，14 项通过。日志在 `build/recent-opponents/qa-r1/`。 |
| C# 与字库 | Unity 自带 Roslyn 通过暂存工程 Bee 的响应文件编译 Runtime 与 Editor，两份退出 0。另用 `glyphs.py` 静态检查 180 条固定文案、测试昵称和数字样本，三款字库缺字为零。Unity 内 `Font.HasCharacter` 与 Play Mode 测试待 Claude 运行。 |
| 列表行、默认框 | 已逐张查看 `cmp-row-offscreen.jpg` 与 `cmp-row-default-frame-offscreen.jpg`。默认头像填到细边框，列表「刪除」笔画一致；装备框用猫耳测试，参考第一行是火焰框，昵称、称号和段位数据也不同。「查看」按负责人决定紧邻「刪除」。 |
| 友人卡头部 | 已查看 `cmp-card-head-offscreen.jpg`。「設置備註」为同款毛笔字。参考与测试昵称、段位、称号不同，无成就行和举报按钮，场别标签因此位置更高。既有段位进度条与原版色块仍有差异。 |
| 备注 | 已查看 `cmp-remark-offscreen.jpg`。深色输入框连续，占位左缘和字形接近，繁体说明的字重与原版相符。参考视频的粒子、背后的头像和走势未在离屏绘图中重绘。实际 IMGUI 的文字基线、聚焦和键盘效果待编辑器确认。 |
| 删除 | 已查看 `cmp-delete-before-offscreen.jpg` 和 `cmp-delete-shared-buttons-offscreen.jpg`。前一张上半来自 QA-R1 前项目的录制，后一张上半取参考视频备注窗的同款按钮。标题、正文与按钮在离屏图中均无混字形。两段给定原版视频里未找到删除确认，原版整窗的对照仍缺参考帧。 |

对照图由 `build/recent-opponents/qa-r1/compare.py` 生成，下半图为按修订后的坐标和资源做的 FreeType 离屏绘制。输出放在 [QA-R1 对照目录](../build/recent-opponents/qa-r1/after/)。已将三个 UI 源文件、测试脚本、来源清单、字体及其 `.meta` 同步至暂存工程，逐文件 SHA-256 已核对。Saber 覆盖仍为 `d9932fd079cbc77c07b14308956b6d3fa34484f7b0b9addbc28086e9e97454e0`。未运行 Unity、Android 真机或双机，未出 APK、改版本号、Git 暂存、提交或推送。

### 第一条可执行下一步

Claude 在暂存工程用既有入口录制 16:9 与 20:9，给 `YUNJIAN_RECENT_PREVIEW` 设置独立的 QA-R1 输出目录。将 20:9 实际截图目录传给 `build/recent-opponents/qa-r1/compare-after.py`，生成带 `-unity.jpg` 后缀的同裁切对照，检查字形、备注聚焦及头像开口。出包与双机验证另行授权。 [预览入口](../dist/previews/2026-12-02-recent-opponents/README.md)

## Claude 审核 QA-R1（2026-12-03 东京时间）

- 用实际 Unity 截图与参考视频逐屏对照（列表行、友人卡头部、设置备注；图在 `dist/previews/2026-12-02-recent-opponents/对照/`）。字体、头像、星期文案、备注输入框均与原版一致；本人信息页标题仍为简体（`editable` 分支），未受影响。
- 另修：删除确认框背景内缩改为 UI_ChangeRemark 的 21.7（左）／17（右），原对称 22 会在金线内侧留透底；`LobbyController.Slice` 九宫格边界按物理像素对齐（复用 `NativePanel.Pixel`，改为 internal），消除备注框和删除框内 1px 透底缝。此改动作用于所有使用该切片的大厅弹窗，幅度不超过 1px。
- DEVELOPMENT.md 在 QA-R1 中被整体转成 LF，已按 HEAD 逐行恢复原换行，现与 HEAD 的差异只有新增行。
- 验证：Unity 暂存工程 16:9／20:9 各 111 项通过（含 74 条文案逐字 `Font.HasCharacter`），R17 回归 193 项通过；证据在 `build/recent-opponents/16x9-qa1b/`、`20x9-qa1b/`、`r17-regression-3/`。Android 真机未测。

## 进入／退出转场（Claude，2026-12-03 14:52 东京时间）

用户指出进入、退出友人界面缺少过渡。按 `友人界面参考.mp4`（66.7 fps）逐帧测定后由 Claude 实现，改动在 `LobbyController.cs` 与 `LobbyController.RecentOpponents.cs`：

- 进入：大厅按 `garden-motion.json` 原版 `out` 补间退场（顶栏、底栏、立绘均为 DOTween 线性，立绘左移 300 并淡出），三块场次牌 0.16 s 内收起（比进入场次页的 0.25 s 快，与参考一致）。点击后 0.18 s 大厅 UI 消失，页面 0.16 s 淡入，背后庭院以 0.28 s 交叉淡化为室内。全程不缩放。
- 退出：返回键沿用 `goingHome`，页面 0.12 s 淡出，0.17 s 时大厅完整入场，室内背景 0.4 s 淡出到庭院。
- 从场次页（Modes）点友人时，退场画面是场次卡片收起而不是场次牌。
- `Fill` 的显式颜色不受 `GUI.color` 影响，暗底的透明度改为乘以页面透明度。
- 已知差异：退出后大厅自身入场（立绘、场次牌）比参考早约 0.1 s。这是启动和建房返回共用的既有入场动画，未改动。
- 测试：`tests/RecentOpponentsReview.cs` 新增转场检查（冻结时钟逐 1/60 s 录制，检查进入时先退场后淡入、淡入完成后可交互，退出时先淡出再回大厅），16:9、20:9 各 119 项通过；R17 回归 193 项、Node 235 项通过。对照图与短片在 `dist/previews/2026-12-02-recent-opponents/转场/`。APK 0.6.48 不含此改动，Android 真机未测。