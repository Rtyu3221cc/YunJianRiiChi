# 云间日麻观战系统第 1 阶段交接

2026-12-03 东京时间。工作区根目录继续使用共享的 `E:\MyWorkSpace_E\YunJianRiiChi`，分支 `main`，接手时 HEAD 为 `8b13658a`。R17、最近对战玩家、友人转场及 0.6.48 的既有改动继续保留。

## 第 1 阶段实现

| 文件 | 改动 |
| --- | --- |
| `app/src/main/assets/engine.js`、`unity/Assets/Plugins/Android/riichi-host.androidlib/assets/engine.js` | 建房保存四档观战设置。增加列表摘要、快捷加入校验、观战请求、内存历史与玩家资料查询。 |
| `app/src/main/java/com/yunjian/riichi/RoomService.java`、`unity/Assets/Plugins/Android/riichi-host.androidlib/libs/riichi-host.jar` | Android 以 WebView 更新的摘要缓存应答列表查询，保留旧 PIN 查询。JAR 已重编。 |
| `unity/Assets/Scripts/LanRoomDiscovery.cs`、`RoomProtocol.cs` | 桌面宿主发布摘要，Unity 客户端扫描列表和解析观战响应。 |
| `unity/Assets/Scripts/LobbyController.Spectate.cs`、`LobbyController.cs`、`LobbyController.RecentOpponents.cs` | 底栏入口、室内观战列表、准备房筛选、快捷加入、倒计时和自动重试。共享原友人页转场。建房高级设置第十行及准备页规则摘要已接入。 |
| `unity/Assets/Scripts/RiichiClient.Spectate.cs`、`RiichiClient.cs`、`TableRenderer.cs` | 分开管理观战与玩家会话。首阶段使用固定视角的只读桌，可退出回列表。 |
| `unity/Assets/Resources/Majsoul/Spectate/` 及对应 `.meta` | 观战行底和下一阶段头像菜单的两张原版图。 |
| `tests/spectate.test.cjs`、`tests/SpectateReview.cs` | 12 项新增 Node 协议检查，及可注入假房间列表的 Unity 预览。 |

表中同格列出的 Unity 脚本均位于 `unity/Assets/Scripts/`。首次进入观战页同时显示准备房和进行中对局。开关状态保留至本次大厅会话结束。准备房显示创建时间，对局显示开局时间，均用本地 `HH:mm`。原版 `OB_bg` 烘焙了四格，三麻使用该图前三格及原右边框排列。列表采用 `NativeScroll`，只绘制与遮罩相交的行。

## 协议与兼容

- UDP 查询 `YUNJIAN-LIST/1 <16位小写十六进制 nonce>`，回应 `YUNJIAN-LIST/1 <nonce> <json>`。整包最多 1,200 UTF-8 字节。客户端使用 UDP 来源 IPv4 和固定 HTTP 端口 8765，按房间实例合并，每 2 秒查询，6 秒无回复移除。Android 和桌面均保留原 PIN 发现分支，列表分支按来源 IP 350 ms 限频，另设每秒 64 个回复的宿主预算。
- 摘要字段为 `roomId,pin,n,rounds,category,phase,matchSeq,createdAt,startedAt,spectate,players`。玩家格字段为 `seat,name,bot,character,skin,titleId,rank3,rank4`。时间为 Unix 毫秒。准备房用 `lobby`，途中结算归入 `playing`。整场终局和禁止观战的进行中房间退出摘要。旧客户端继续用 PIN 手工加入。
- 快捷加入发 `join {pin,roomId,requireLobby:true}`。服务端在处理玩家活动、凭据与座位前检查实例、阶段、空位，分别回 `ROOM_CHANGED`、`ROOM_STARTED`、`ROOM_FULL`。错误留在列表并立即触发扫描。
- `spectate {roomId,pin,matchSeq}` 返回 `spectatorToken,state,seq`。`spectatorState {spectatorToken,seat,sinceSeq,wantWaits}` 按视角给桌面，重复相同帧、视角和听牌开关返回 `unchanged`。`SPECTATE_WAIT` 附 `retryAfterMs`，等待者不占名额。每宿主 8 个会话，按主机单调时钟 30 秒无轮询回收。客户端主动退出发送 `spectatorLeave`。
- `playerCard {token,seat}` 只允许查询同桌其他真人。`playerCard {spectatorToken,seat,seq}` 使用该会话最近下发帧中的资料版本，失效帧返回 `CARD_FRAME`。老玩家资料缺完整档案时用昵称、外观、称号和段位。牌桌卡 UI 由第 2 阶段调用此请求。
- 双方混用时，旧建房请求与旧存档的观战档位为 0。旧宿主继续提供 PIN 查询。新桌面端通过 `createdAt` 判断宿主视图是否支持列表协议。UDP 只传上列摘要字段，局域网设备能看到 PIN。

## 快照与第二阶段接口

`ObserverHistory` 按已提交的桌面版本及表情序号采样。逐帧编码保存允许对外展示的桌面、历史听牌计算所需的手牌与规则输入。各座资料以编码内容去重引用。普通变更按 250 ms 合并，开局、换小局和整场终局保留独立帧。全宿主共用 2,048 帧与 8 MiB 编码预算，保留 330 秒及窗口前一帧。内存实际驻留量受 WebView JS 对象和字符串表示影响。

快照选择最近且 `t <= now - delay` 的帧。溢出后若缺少合格帧，服务端继续等待。房主重启从恢复时刻重新累积延迟。续局后，旧令牌仍按原 `matchSeq` 读到该场终局。快照、资料缓存、观战令牌只在进程内存中。服务端输出只含当前视角的手牌及合法的公开结算数据。

第 2 阶段可从 `RiichiClient.Spectate.cs` 的 `spectatorState`、`spectatorSeq`、轮询和退出函数接入。视角切换需重画同序号新视角，忽略迟到的旧视角响应。首阶段进入固定座位 0，在现有牌桌上提供临时返回按钮。桌面音效、设置齿轮、头像菜单、听牌开关、正常对局信息卡、终局自动回列表及桌面入场淡化仍待第 2 阶段。左侧扳手届时按可用的只读项决定。资料卡省略举报与备注动作。

## 参考素材

包号按 `build/apk-rank-title-study/bundle-config.json` 中 `BundlesInfo` 的零基顺序。原始 APK 为 `dist/Majsoul_4.0.16_MC.apk`。核对了三段参考视频的画面，抽帧在 `build/spectate-reference/`。下表的资源位置相对 `unity/Assets/Resources/Majsoul/`。

| 画面 | 包号与节点 | 资源及处理 |
| --- | --- | --- |
| 大厅入口 | 4120 `UI_Lobby/container_btns/btn_guanzhan` | 复用 `Lobby/Sprites/Main/btn0.png`。 |
| 观战页 | 4033 `UI_Ob/top/{node,btn_back}`、`UI_Ob/content`、`UI_Ob/content/scrollview/Mask/content/templete/{bg,mode,time,p0…p3}`，背景与行底来自 4126 | 复用 `RecentOpponents/bg_container.png`、`rank_bg.png`、`Profile/Rank/`。导出 `Spectate/OB_bg.png`（pathID `7634237490340075586`）。工具区用 `Characters/UI/btn_rand_bg.png`、`btn_rand_slider.png` 替换 `UI_Ob/content/check_friend`，保留要求的一个筛选开关。 |
| 倒计时 | 4105 `UI_WaitOb/root/{bg0,tips,sec,second,btn_confirm,btn_close}`，配图来自 4256 | 根框 550×350，中心向下 20。复用 `Lobby/Sprites/Necessary/{bg,frame,decorate_left,decorate_right,button_light,btn_close}.png`，同 APK 像素核对一致。原 prefab 中分隔线父节点关闭。 |
| 头像弹出菜单 | 4246 `UI_DesktopInfo/container_players/container_player_*/btn_head/{btn_seeinfo,btn_change}`，4252 `checkinfo`、`OB_icon` | 导出 `Spectate/{checkinfo,OB_icon}.png`（pathID 分别为 `2123108246112163246`、`7160895780621841714`），供第 2 阶段使用。 |

## 本轮验证

| 检查 | 实际结果 |
| --- | --- |
| `node --test --test-isolation=none tests/*.test.cjs` | 247 通过，0 失败。已有 235 项，新增 12 项。记录在 `build/spectate-full-node.log`。 |
| `python -m unittest discover -s tests -p test_character_inputs.py` | 用 Codex 运行时 Python 执行，14 通过。 |
| Unity 配套 Roslyn | 以暂存工程 Bee 的引用和根目录源码编译 Runtime 136 个源文件及 Editor 84 个源文件，含两个检查入口。两者均退出 0，日志在 `build/spectate/managed-compile/`。 |
| Android 宿主 | 执行 `scripts/compile-unity-host.ps1 -EditorPath "D:\Unity\Lib\6000.6.4f1\Editor\Unity.exe"` 成功。javac 提示 Java 8 bootstrap class path 警告。 |
| 素材与字库 | 抽帧核对原版布局，复用的倒计时六张图像素一致，四组固定文案所用字体均覆盖。Unity 渲染和 Android 双机尚待运行。 |

| 文件 | SHA-256 |
| --- | --- |
| 两份 `engine.js`（逐字节一致） | `09b7e602bbc065af1343aaca20961ac7dc2792070537805050b82f0b90337d19` |
| `riichi-host.jar` | `61f0f04b73720ae21af408a0b748363daad6ff9fc2fd8564afb35ad9011e239c` |
| `Spectate/OB_bg.png` | `c9276128678064237a5261f0b49079169b2091a07b4d2a07d6108e7469704b55` |
| `Spectate/checkinfo.png` | `4f4fff6a7d1bd65c0cddc470fe6b661e0d2beaece204a75f708616bb456171af` |
| `Spectate/OB_icon.png` | `0bbd4ea283efe32a1c0b5d99c9a92c98318f15e85393489651a8469a760d723b` |
| `tests/SpectateReview.cs` | `4427b474bac2db76fe0ba7dc4cdf990169a9db59d4cfc8a2f52b41f1d2d90f02` |
| 暂存工程 `Assets/Scripts/CharacterPackService.cs` Saber 覆盖 | `d9932fd079cbc77c07b14308956b6d3fa34484f7b0b9adddbc28086e9e97454e0` |

## Claude 的预览入口

本轮没有向 `build/phone-test-r24/stage/unity` 写入文件。若使用该暂存工程，先对照上面文件清单，仅同步本轮 Unity 脚本、新脚本的 `.meta`、`Spectate` 素材和对应 `.meta`。做联机预览时另同步 Android 宿主的引擎和 JAR。同步前后可用 `Get-FileHash -LiteralPath` 检查明确路径，保留暂存工程的 Saber 覆盖及其它本地变更。

在仓库根目录执行。将 `tests/SpectateReview.cs` 放入所选预览工程的 `Assets/Editor/`，下面用暂存工程举例。两个进程依次执行，用 Game View 渲染截图。

```powershell
$project = (Resolve-Path 'build/phone-test-r24/stage/unity').Path
$unityEditor = 'D:\Unity\Lib\6000.6.4f1\Editor\Unity.exe'
Copy-Item -LiteralPath 'tests/SpectateReview.cs' -Destination (Join-Path $project 'Assets/Editor/SpectateReview.cs')

foreach ($ratio in @('16x9', '20x9')) {
    $env:YUNJIAN_SPECTATE_PREVIEW = Join-Path (Get-Location) "build/spectate/review-$ratio"
    New-Item -ItemType Directory -Force -Path $env:YUNJIAN_SPECTATE_PREVIEW | Out-Null
    $editorArgs = @('-projectPath', $project, '-executeMethod', 'YunJian.Riichi.Editor.SpectateReview.Run',
                    '-spectateReviewExit', '-logFile', (Join-Path $env:YUNJIAN_SPECTATE_PREVIEW 'editor.log'))
    if ($ratio -eq '20x9') { $editorArgs += '-spectateWide' }
    $process = Start-Process -FilePath $unityEditor -ArgumentList $editorArgs -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "观战预览失败 $ratio" }
}
```

`report.json` 和 PNG 覆盖空列表、三／四麻混排、开关、滚动裁切、倒计时确认及关闭、进入／退出关键帧、高级设置和请求实际取值。对照参考视频检查这些画面，随后按已有友人和 R17 检查流程回归转场与房间。真实联机验证覆盖同 PIN 多房主、快速加入竞态、倒计时到零自动入场、Android 前后台和 2 秒刷新／6 秒移除。

本轮未启动 Unity、未打 APK、未改版本号，未暂存、提交、推送或发布。

## 第 2 阶段

2026-12-03 18:50 东京时间。工作区继续沿用 `main`。Claude 已验收第 1 阶段的协议和双比例画面。下面的执行记录仅涵盖本轮。

### 实现与改动文件

| 文件 | 改动 |
| --- | --- |
| `LobbyController.Spectate.cs`、`LobbyController.cs` | 准备房标题右侧显示「準備中 x/n」，筛选开关开启时显示金色轨道。高级设置四字按「便捷提示」同列的 191×66 范围布字。倒计时使用全角冒号，牌桌进出复用观战列表和室内背景。 |
| `RiichiClient.cs`、`RiichiClient.Spectate.cs`、`RiichiClient.HandDrag.cs`、`RoomProtocol.cs`、`TableRenderer.cs` | 独立观战会话和桌面渲染。选中视角立即旋转公开桌面，旧手牌和动效清空，新手牌从当前视角的回包补齐。同序号仍重画，忽略迟到回包。右上打开现有设置或退出。右下听牌开关保存在本机，只在开启时向宿主请求听牌资料。 |
| `TableEffects.cs`、`PlaylistAudio.cs`、`ResultPresentation.cs`、`NativeSettingsUi.cs` | 复用出牌、鸣牌、立直、和牌的音效、语音与动效队列。观战结算自动展示，随后随宿主继续下一小局。整场终局、房间关闭和会话失效都会返回列表并提示。观战走独立入口，故无本机战绩、最近对战、准备或自动确认写入。设置里的手牌整理项对观战隐藏。 |
| `RiichiClient.TableProfiles.cs`（含新 `.meta`）、`LobbyController.PlayerInfo.cs`、`NativePanel.cs` | 头像菜单及独立的 `playerCard` 请求。观战中其他真人有信息和摄像机，AI 有摄像机，当前真人只提供信息。正常对局的其他真人只提供信息。点空白或重复点头像收起，关闭菜单的点牌手势被消费。资料卡复用友人卡主体和空态。 |
| `RecentOpponents.cs`、`PlayerTitles.cs`、`unity/Assets/Resources/Majsoul/Profile/title-rules.json` | 公开资料补充可选的金、银、铜成就数。原 APK 的成就稀有度按 ID 补进项目已支持的 303 条规则。旧玩家缺资料时沿用身份字段和各区块空态。 |
| `app/src/main/assets/engine.js`、`unity/Assets/Plugins/Android/riichi-host.androidlib/assets/engine.js` | 公开资料的可选 `achievements:{gold,silver,bronze}` 只读取三个有界整数。延迟观战使用历史帧对应的资料版本，资料缺失时可省略此字段。 |
| `tests/spectate.test.cjs`、`tests/SpectateTableReview.cs`、`tests/spectate-loopback.cjs` | 新增成就字段合法性与历史版本用例，双比例 Unity 检查及只监听回环地址的真实 JS 引擎宿主。 |

未展开目录的 Unity 脚本均位于 `unity/Assets/Scripts/`。本轮复用已有纹理与 GUID。

### 原版坐标和时间

- APK 4246 `UI_DesktopInfo/container_players/container_player_*/btn_head/{btn_seeinfo,btn_change}` 提供四向头像菜单的相对位置。图标使用第 1 阶段从 4252 导出的 `Spectate/{checkinfo,OB_icon}.png`。三麻走现有座位映射。普通对局沿用现有头像位置。
- APK 4246 `UI_DesktopInfo/container_righttop/{btn_set,btn_leave}` 与 `switch_tingpai/{btn_tingpai_on,btn_tingpai_off,text_bg}` 提供设置、退出及听牌开关的位置。已有图像在 `unity/Assets/Resources/Majsoul/UI/`。
- APK 3925 `UI_PlayerInfo/Root/PageMJStatistics/Achievement` 提供成就条、分隔线及奖牌位置。已有纹理位于 `unity/Assets/Resources/Majsoul/Profile/Native/`。
- 视频 3 约 62.886 fps，帧号从 0 开始。第 612 帧（9.732 s）仍为桌面，613（9.748 s）出现外框，615（9.780 s）达到最大尺寸，约 619（9.843 s）稳定。635（10.098 s）出现资料主体，637（10.129 s）出现立绘。744（11.831 s）是最后一帧完整资料，745（11.847 s）开始收缩并退去立绘，750（11.926 s）回到桌面。实现采用约 0.095 s 的外框缩放、0.350 s 的主体出现时点、0.382 s 的立绘出现时点与 0.100 s 的关闭动画。对照帧在 `build/spectate-phase2/profile-frames-{0,1,2}.jpg`。
- 本项目从列表直接淡入牌桌，原版加载进度条省略。退出时牌桌先在 0.15 s 内淡黑，列表再用 0.20 s 显现。观战左侧扳手因现有面板没有适用的只读项而隐藏。牌桌资料卡省略举报、备注与成就详情跳转，只展示已有本地成就的统计。选视角时，远端回包到达前手牌区域短暂留空。

### 本轮实际验证

| 命令或检查 | 结果 |
| --- | --- |
| `node --test --test-isolation=none tests/*.test.cjs`（Node 24.21.0） | 248 通过，0 失败。观战组 13 项。日志 `build/spectate-phase2/node.log`。 |
| Codex 运行时 Python 执行 `-m unittest discover -s tests -p test_character_inputs.py` | 14 通过。 |
| Codex 运行时 Python 执行 `build/spectate-roslyn.py` | Unity 6000.6.4f1 配套 Roslyn。Runtime 137 个源文件及 Editor 85 个源文件均退出 0。Editor 包括新旧检查脚本。日志 `build/spectate-phase2/roslyn.log`。 |
| `node build/spectate-phase2/loopback-smoke.cjs` | 在临时回环端口用真实引擎验证三／四麻视角、听牌、同序号换手牌、观战资料卡、出牌事件、小局、终局、离开，以及正常对局加入后查询同桌资料。 |
| `git -c core.whitespace=cr-at-eol diff --check` | 通过。检查保留 CRLF，不修改 Git 配置。 |

主引擎与 Android 引擎 SHA-256 均为 `80f091d84e451320afaac0b384aacb96c03ae16ded5323773de57733752c683e`。暂存工程的 `Assets/Scripts/CharacterPackService.cs` 仍为 `d9932fd079cbc77c07b14308956b6d3fa34484f7b0b9adddbc28086e9e97454e0`。未同步暂存工程、未启动 Unity、未做 Android 双机、未打 APK 或改版本号。Git 暂存区为空。

### Claude 的双比例回环预览

如使用暂存工程，先按上表仅同步本轮 Unity 变更的脚本、新脚本的 `.meta` 和 `Profile/title-rules.json`。用 `Get-FileHash -LiteralPath` 对源和目标逐个比对。保留暂存工程的 Saber 文件。回环用仓库根目录的 JS 引擎，由 Node 直接启动，无需再次编译 JAR。预览独占本机 8765。

在仓库根执行以下 PowerShell。使用普通 Game View，按顺序跑两种比例，不加 `-batchmode`。使用根工程预览时，将第一行路径指定为 `unity`。

```powershell
$project = (Resolve-Path 'build/phone-test-r24/stage/unity').Path
$editor = 'D:\Unity\Lib\6000.6.4f1\Editor\Unity.exe'
$reviewRoot = (Get-Location).Path
$testScript = Join-Path $project 'Assets/Editor/SpectateTableReview.cs'
Copy-Item -LiteralPath 'tests/SpectateTableReview.cs' -Destination $testScript
$hostLog = Join-Path $reviewRoot 'build/spectate-phase2/host.log'
$hostErrors = Join-Path $reviewRoot 'build/spectate-phase2/host-errors.log'
$reviewHost = Start-Process -FilePath (Get-Command node).Source -ArgumentList 'tests/spectate-loopback.cjs' `
    -WorkingDirectory $reviewRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput $hostLog -RedirectStandardError $hostErrors
try {
    $hostReady = $false
    for ($attempt = 0; $attempt -lt 20; $attempt++) {
        if ($reviewHost.HasExited) { throw "观战回环宿主已退出，请检查 $hostErrors" }
        if (Select-String -LiteralPath $hostLog -Pattern 'listening on 127.0.0.1:8765' -Quiet) { $hostReady = $true; break }
        Start-Sleep -Milliseconds 250
    }
    if (-not $hostReady) { throw "观战回环宿主启动超时，请检查 $hostErrors" }
    foreach ($ratio in @('16x9', '20x9')) {
        $env:YUNJIAN_SPECTATE_TABLE_PREVIEW = Join-Path $reviewRoot "build/spectate-phase2/review-$ratio"
        New-Item -ItemType Directory -Force -Path $env:YUNJIAN_SPECTATE_TABLE_PREVIEW | Out-Null
        $editorLog = Join-Path $env:YUNJIAN_SPECTATE_TABLE_PREVIEW 'editor.log'
        $argsForEditor = @('-projectPath', ('"{0}"' -f $project),
            '-executeMethod', 'YunJian.Riichi.Editor.SpectateTableReview.Run',
            '-spectateTableExit', '-logFile', ('"{0}"' -f $editorLog))
        if ($ratio -eq '20x9') { $argsForEditor += '-spectateTableWide' }
        $reviewEditor = Start-Process -FilePath $editor -ArgumentList $argsForEditor -Wait -PassThru
        if ($reviewEditor.ExitCode -ne 0) { throw "观战牌桌预览失败 $ratio，请检查 report.json 和 editor.log" }
    }
} finally {
    if (!$reviewHost.HasExited) { Stop-Process -Id $reviewHost.Id }
}
```

每种比例预计输出 `report.json`、25 张 PNG、78 张等间隔 1/60 s 的 JPG。四组帧序列在 `frames/enter-four`、`frames/exit-to-list`、`frames/card-open`、`frames/card-close`。脚本通过真实宿主拉牌桌和资料，也检查菜单阻止正常玩家误出牌、终局后未发送确认、房间关闭后回列表。使用第 1 阶段的 `SpectateReview.Run` 再截混排、筛选、倒计时和高级设置，核对四项视觉返工。真机继续检查音频、手势和两台设备实际观战。

### 验收返工

2026-12-03 19:08 东京时间。Claude 的上一轮预览报告为 16:9 和 20:9 各 57 项通过，每种比例 25 张 PNG、78 张动画帧。返工新增的 Unity 断言与截图待重跑。

- 资料卡点击即打开外框，并调度 `playerCard`。主体出现时点为外框打开后 0.095 s 与实际回包时间两者中较晚者，立绘在主体之后约 0.03 s 出现。早回包只等外框动画完成，慢回包到达即显示主体。失败以现有「玩家資料」提示替换外框。关闭、切视角、座位或会话变化会让旧请求失效，回包不会重开卡片。
- `10-readonly-scores.png` 是积分转移开头。玩家与观战均进入 `ResultPresentation.Scores`，按服务端绝对座位取名字、点数、增减与名次，按当前视角旋转卡片位置。两种视图的同一引擎版本提供相同积分和转分数据。0.8 s 前显示旧点数，0.8–2.45 s 滚动到新点数，原名次保留到 2.45 s，之后从 2.70 s 起逐席揭示新名次。图中 +8000 的那位首帧显示原先同分时的 2 位、25000 点，动画结束显示 1 位、33000 点。结算绘制逻辑沿用现有实现。
- `tests/SpectateTableReview.cs` 保留 Claude 在 `ValidationScreen` 后跨过入场延迟的 `At(clock + .6f)`。回环宿主可挂起指定资料请求。动画序列在第 8 帧截空框等待，第 10 帧放行回包并检查主体出现，第 12 帧检查立绘。另查快回包、提前关闭并切视角后释放旧回包、请求失败，以及三／四麻同一结算帧的绝对座位积分、名次和视角卡槽映射。两种比例各预计输出 30 张 PNG、78 张动画帧。

| 文件 | 改动 |
| --- | --- |
| `unity/Assets/Scripts/LobbyController.PlayerInfo.cs` | 将开框与填充资料分开，用动画结束时点和实际回包时点驱动内容显示。 |
| `unity/Assets/Scripts/RiichiClient.TableProfiles.cs` | 点击时开框、独立跟踪请求，处理失败、关闭和会话变化。 |
| `tests/SpectateTableReview.cs`、`tests/spectate-loopback.cjs` | 资料回包挂起／释放／失败，检查关闭后切视角，截取三／四麻转分的起始与结束画面。 |
| `tests/spectate.test.cjs` | 用真实引擎结算逐个比较三／四麻的所有观战视角与普通玩家视图。 |

本轮执行 `node --test --test-isolation=none tests/*.test.cjs`，249 通过、0 失败。用 Codex 运行时 Python 执行 `-m unittest discover -s tests -p test_character_inputs.py`，14 通过。用 `build/spectate-roslyn.py` 编译，Runtime 137 个、Editor 85 个源文件，均退出 0。另运行 `node build/spectate-phase2/rework-smoke.cjs`，通过真实回环验证三／四麻卡片快速回包、挂起后释放、失败和所有视角的点数／点差比较。日志位于 `build/spectate-phase2/rework-node.log` 与 `build/spectate-phase2/rework-roslyn.log`。

Claude 沿用上面的双比例命令，将输出设为 `build/spectate-phase2/rework-review-$ratio` 以保留上次截图。使用暂存工程时同步改过的两个 Unity 脚本和新版 `SpectateTableReview.cs`，回环从仓库根运行新版 `tests/spectate-loopback.cjs`。优先对照结算起始图和 `-final.png`，再看 `05-observer-card-waiting.png` 与 `frames/card-open`。本轮未启动 Unity 或写入暂存工程。

## Claude 审核与用户追加修改（2026-12-03 19:50 东京时间）

- 审核：两阶段代码与画面均对照三段参考视频逐屏检查。观战回包只含当前视角手牌，日志、pending、UDP 摘要无凭据或私有牌。倒计时框与原版几乎逐像素一致；列表、牌桌布局、头像菜单、听牌开关、资料卡与参考一致。资料卡改为点击即开外框、回包后立即显示主体（原版约 0.35 s 空框判断为服务器等待，不复刻固定延迟）。结算首帧旧名次属转分动画起点，玩家与观战一致。
- 测试修正：`tests/SpectateTableReview.cs` 的 `Enter()` 在 `ValidationScreen` 后加 `At(clock + .6f)`，否则冻结时钟停在友人页共用的 0.18 s 入场延迟前，列表行不绘制。
- 用户追加：只有信息按钮时 `PortraitAction` 把 x 偏移置 0，居中在头像下方同一行（自家底部座位沿用原版在头像上方的那一行，也居中）；观战听牌开关、文字底和字号按 0.85 缩放，中心不变（`RiichiClient.TableProfiles.cs`、`RiichiClient.Spectate.cs`）。正常对局左侧原有小「听牌」开关未改。
- 验证（Claude 实际运行）：Node 249、Python 14；Unity 暂存工程列表 34+34、牌桌 85+85、友人页 119、R17 193 全部通过，证据在 `build/spectate-final/`，预览在 `dist/previews/2026-12-03-spectate/`。Android 真机／双机未测：需确认 UDP 列表扫描、前后台、延迟快照内存与八路观战轮询性能。