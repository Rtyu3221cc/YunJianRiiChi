# 云间日麻 · 七项手机反馈交接

## 异议

第 6 项建议优先换用工程内现成的完整字体。实测工程内的 17 份 Unity 字体均有缺字。覆盖最接近的 SimHei 和方正正中黑仍缺 7 个装扮字符。改用本机 Blender 5.2 自带的 OFL 版 Noto Sans CJK SC Regular 2.004，裁出一份 **987 字符、401,316 字节**的字体。资源名称和同一行的标点、进度数字统一由该字体绘制。新字体及授权在 `unity/Assets/Resources/Majsoul/Font/resource-names*`。

## 七项核查与改动

1. **非房主 AI 接管。** 旧按钮受请求的 `Busy` 限制，`Send` 也会在忙时立即退出。引擎 `engine.js:728` 的 `state` 直接返回当前视图，`_waiting` 无挂起读取的分支。异步轮询期间存在按钮不可点的窗口，回环和 Wi-Fi 的耗时差异未测。现在点击即记录目标，图标立即反映目标。纯 `state` 轮询期间可通过 `SessionRequest` 独立发送。发送时使已在途的旧轮询失效，包括旧快照和旧网络错误。出牌等命令及会改写托管状态的 `resume` 执行期间先排队，命令结束后的首帧优先发送。在途切换按最新目标合并，失败恢复已确认状态并显示现有连接提示。见 `RiichiClient.Session.cs:23–91,236`、`RiichiClient.cs:18,215,242,326,362`。编辑器检查借助实际按钮使用的回调和模拟在途轮询，覆盖立即发送、旧轮询失效、命令结束后发送、失败回退，见 `tests/SevenFixesReview.cs:188`。
2. **托管难度。** 真人托管始终传入难度 **2（普通）**，房间电脑才使用房间设置 `s.aiLevel`。见 `app/src/main/assets/engine.js:433`。
3. **三麻牌桌。** 旧映射在 `mod n` 后把三麻将的两个对手固定到上、左。现在统一使用 `(seat - you + 4) % 4`。方位 0／1／2／3 对应下／右／上／左，世界 yaw 分别为 0°／−90°／180°／90°。绝对椅子 3 在三麻中空着。四麻的方位、锚点、旋转及喊话布局与旧映射逐项等价。见 `TableRenderer.cs:238` 和下方审查表。
4. **默认装扮排序。** 以 Android／Windows 资源目录的 `defaults` 为依据，复用 `WardrobePackService.Fallback(category)`。`WardrobeLoadout` 字段无默认初始化。`WardrobeSelection.Get` 的旧偏好缺省值取目录第一项，例如鸣牌指示取到 `mpzs_shandian`，而两端资源目录都将 `effect_zhishi` 声明为「普通引导」。排序把声明的默认项提到第一，其余仍按原来的已安装优先和稳定目录顺序。四个原首项与声明默认不同的类别为桌布、和牌特效、立直特效、鸣牌指示。见 `WardrobePackService.cs:57`、`WardrobeCatalog.cs:24,72`、`LobbyController.Wardrobe.cs:41,164`、`LobbyController.WardrobeShared.cs:43`、`LobbyController.RoomCustomization.cs:70`。排序只作用于卡片清单。
5. **开局准备按钮。** 使用原 `LanUrl/WardrobeLanUrl` 条件。局域网可用时主色在第一格，局域网不可用且 GitHub 可用时主色在第二格。四个按钮均 320×72、字号 30。第一行中心 X = 600／960／1320，按钮间净距 40。房主第一行 Y = 650，取消按钮 X = 800、Y = 752。非房主面板 Y = 258、高 564，第一行 Y = 693，以面板中心 Y = 540 收紧布局。标题标签到面板上沿 50，按钮组末端到下沿 57。Pillow 以实际 `Lobby/Fonts/brush.ttf` 测得「取消本次开局准备」30 px 的进宽为 **240 px**，墨迹包围盒为 `(0,5,240,35)`，按钮两边各有约 40 px。见 `ResourceRoomCoordinator.cs:85,104–140`。四个 `room-resource-*` ID 沿用原值，`CharacterPackExperiment.cs:65` 仍可按 ID 点击。新预览检查主色 ID 和实际目标矩形。`deco-prompt-equip` 与 `resource-prompt-download` 属各自下载弹窗，现有验收入口见 `ResourceUiR23Review.cs:36,42`。
6. **资源名称字体。** fontTools 核对了角色目录及双平台包目录的 127 个角色名、装扮目录的 402 条物品名（401 个不同名称）、双平台各 529 条装扮包名（426 个不同名称）。旧字体及替换点如下。
7. **最近对战分隔线。** `frame_long` 原图为 1024×128。Pillow 扫描右侧亮线在 **653–656 列**，含邻接暗边的搬移带为 **651–658 列**，以 **643–650 列**补原位，列号从 0 起。行组内亮线中心 X 从 **919.139** 移到 **1087.843**。原亮线 X 范围 916.354–921.924，新亮线 1085.057–1090.628。新亮线右缘到「查看」左缘与「刪除」右缘到行框右内边（X = 1428.822）的间距均为 **12.522**。三麻段位背景最右 X = 919.280，距新搬移带左缘 162.992。按钮 X = 1103.15、1260.3。绘制使用原 1426×175 缩放，五条 UV 带共用带滚动组偏移的物理像素边界。见 `LobbyController.RecentOpponents.cs:11,49–79,182,206`。1600×900、1600×720、3120×1440 的静态像素坐标计算均得到连续边界，Unity 合成效果待截图。

### 资源字体逐处核对

| 文字 | 旧字体 | 本轮 |
| --- | --- | --- |
| 开局准备「本机缺少」 | `Settings/body.ttf` | 整行资源名、前缀、标点和数量使用新字体。`ResourceRoomCoordinator.cs:117` |
| 加载条百分比、`preloadLabel` | `Settings/body.ttf`，装扮包名经 `WardrobePackService.Preload` 回调 | 整行使用新字体，覆盖角色预加载说明和装扮包名。`ResourceRoomCoordinator.cs:63,67,149` |
| 局域网／GitHub 在途阶段、错误、玩家进度 | `Settings/body.ttf` | 阶段来自下载服务的固定状态文案、错误和百分比。头像下显示 `player.name` 房间昵称。传输服务只处理数据。`ResourceRoomCoordinator.cs:120,161` |
| 角色资源列表及单件弹窗 | `Settings/body.ttf` | 名称标签使用新字体。`CharacterResourceUi.cs:49,72` |
| 装扮资源列表及单件弹窗 | `Settings/body.ttf` | 名称标签使用新字体，覆盖 `Name(id)` 的包名后备路径。`WardrobeResourceUi.cs:21,40,64` |
| 批量下载预算、网络提示和标题 | `Settings/body.ttf`／`Lobby/Fonts/brush.ttf` | 显示数量、体积、网络或固定类别名。名称统一入口在 `ResourceDownloadUi.cs:30`、`NativePanel.cs:55`。 |

- `Settings/body.ttf`／`Lobby/Fonts/advanced.ttf` 缺角色字符 **喰、辻**。装扮物品名／包名均缺 **U+00A0 不换行空格、・、리、마、작、치、탁**。「蛇喰梦子」和「桃喰绮罗莉」都会经过缺「喰」的旧字体。
- `Settings/description.ttf`、`Font/game.ttf`、`Characters/Fonts/SimHei.ttf`、`TablePolish/name-font.ttf` 和 `RecentOpponents/fzzzhongk.ttf` 全部覆盖 127 个角色名，装扮均缺上述 7 个字符。角色名书法字体另缺「涡」「－」及准备文案的「项」。
- 新字体 cmap 覆盖全部被测名称、相关标签文案、空白与标点。SHA-256 为 `e795d58e46d294ec2e471e74fa2ac4133f106d114a818a2cf72c73b59da62988`。实际 Unity Font 导入和屏幕显示由预览脚本检查。包目录扩充后可用 `build/seven-fixes/build-name-font.py` 从本机字体重切子集。

## 第 3 项逐处审查

| 视角 | 下（0） | 右（1） | 上（2） | 左（3） |
| --- | --- | --- | --- | --- |
| 三麻 you=0 | 0 | 1 | 2 | 空 |
| 三麻 you=1 | 1 | 2 | 空 | 0 |
| 三麻 you=2 | 2 | 空 | 0 | 1 |
| 四麻 you=1 | 1 | 2 | 3 | 0 |

| 命中位置 | 处理结论 |
| --- | --- |
| `TableRenderer.cs:238,375,379` 的 `RelativeSeat/Angle/SeatAngle/Seat/SeatAnchor` | 用 `PhysicalSeat` 代替旧落座映射。绝对座位继续用于房间数据和缓存索引。 |
| `TableRenderer.cs:633,698,706,728,950` 普通、暗置与翻开手牌 | 对手座位组的父变换及左右／对面间距从 `Angle` 更新。自家手牌仍使用当前视角的前景相机和手牌顺序。 |
| `TableRenderer.cs:319,361,370,497,509,827,832,841,850,874,998` 牌河、鸣牌、副露、和牌落牌及找不到实际牌时的落点 | 全部通过座位父变换或 `Angle` 派生。副露串的 `-`、`=`、`+` 与横放牌槽沿用现有出牌顺序语义。本轮无原版三麻横放方位的直接证据。 |
| `TableRenderer.cs:275,355,635` 立直棒。`RiichiDiscardVisual.cs:42`、`WinTileEffect.cs:69`、`NativeParticleEffect.cs:69` 立直特效 | 棒槽和层级随角度旋转。立直特效从统一函数取物理槽号，素材层接收该槽号并继续使用既有旋转规则。 |
| `TableRenderer.cs:766,1058`、`NativeReviewLayout.cs:9` 拔北 | 四个 `babei_1..4` 锚点直接接受物理槽。避让按实际 Transform，玩家方向的累加沿用原偏移。 |
| `TableRenderer.cs:630–642`、`ReferenceScoreHub.cs:64,72` 中央计分盘 | 按占座玩家循环，用新角度放置风位、分数和回合灯。空椅子的一侧只留盘面。局数、剩余牌数继续用引擎值。 |
| 牌山、骰子、开门 | 当前 Unity 牌桌有剩余牌数和宝牌指示，未发现独立牌山、骰子或开门的绘制入口。`HandOpening.cs:54` 识别庄家的实际摸牌，沿用服务器绝对座位。 |
| `RiichiClient.cs:632`、`RiichiClient.TableProfiles.cs:24,44,48`、`TableEmotes.cs:44,74` | 头像、名牌、资料按钮命中区和聊天气泡的屏幕锚点都用物理槽。资料请求仍传绝对座位。 |
| `TableEffects.cs:248,311,342,481,527,538,644,667` | 手型资源、喊话使用物理槽。进场手、立直携牌、和牌效果、可鸣牌效果随实际牌面或 `SeatAngle` 旋转。 |
| `NativeAnnouncements.cs:12,25`、`NativeCallouts.cs:41` | 前者将物理槽转素材序号（0→2、1→3、2→0、3→1）。后者直接使用四方向素材槽。 |
| `NativeWinPlayback.cs:45,111` | 荣和沿放铳座、自摸沿和牌座取物理槽，节点旋转沿用素材自身约定。 |
| `ResultPresentation.cs:294,317,343,351`、`NativeReviewLayout.cs:15–17` | 流局听牌提示、点数卡和转分箭头用物理位置。资源有 `player_0..3` 和 12 条有向箭头。积分、增减、排名和牌谱数据继续按绝对座位取值。 |
| `TableRenderer.cs:656`、`HandRevealMotion.cs:25` | 流局翻手牌延迟按自家、左右及对面区分，使用固定椅子方位。 |
| `RiichiClient.Spectate.cs:104,120,143,246`、`RoomProtocol.cs:33` | 观战切换时把被观察座写入 `view.you`，清理原视角并以新视角渲染。HUD、牌桌、结算共用映射，喊话也使用当前视角。 |
| `YakumanCinematic.cs:22`，`RuntimeValidation.cs:691,950` | 役满展示选择、历史用例枚举继续按出牌顺序或绝对座位，循环上界仍为人数。 |
| `TableRenderer.cs:39`，`ResultPresentation.cs:149,191,340,415` | 命中分别是三麻万子宝牌循环、暗杠第 4 张、局数及起点。 |
| `LobbyController.cs:761,767`、`RiichiClient.cs:626`、`LobbyController.Spectate.cs:225,244,247`、`LanRoomDiscovery.cs:168` | 模式文案、列表房间人数与布局缩放、段位选择、UDP 参数校验沿用人数。观战列表按名单顺序排列。 |
| `RankRules.cs`、`PlayerRecord.cs`、`PlayerTitles.cs`，大厅及其他测试中的 `n==3` | 段位、初始分、玩法界面、模拟人数、拔北用例数量等按玩法人数取值。 |
| `NativeEffectR11Import.cs:18` 的 `Physical(path)`、其他文件的 `Quaternion.Angle`／`Vector3.Angle` | 这组命中分别是资源路径转换、实际旋转夹角。 |
| `app/src/main/assets/client.js:87` 及宿主同名网页 | `seatAt` 属独立旧版 WebView／网页牌桌。此次反馈的界面入口为 Unity，加载规则的 `engine.html` 只运行引擎。 |
| `ReviewValidation0523.cs:27`、`ReviewValidation0525.cs:22`、`RuntimeValidation.cs:526`、`ReviewValidation0535.cs:27`、`SocialPreferencesReview.cs:50,71` | 更新拔北期望及喊话签名，覆盖三／四麻和轮转。 |
| `tests/CharacterHandReview.cs:71`、`tests/SpectateTableReview.cs:249`、`tests/UiPolishR15Review.cs:85,89` | 更新手型、观战结算卡槽和 R15 三麻空椅子断言。新预览的四个视角独立给出预期槽位。 |

物理槽只用于四方向数组、旋转及画面锚点。协议副露来源、积分、引擎玩家数组及排序仍以绝对座位或轮转关系索引。Unity 运行代码中的旧 `RelativeSeat`、`NativeReviewLayout.Physical`、`ScoreSlot` 映射已移除。

## Claude 编辑器截图

在仓库根用 PowerShell 执行。沿用 Unity 6000.6.4f1 暂存工程及其缓存，只同步本轮涉及的文件，再用普通 Game View 起两种分辨率。保留暂存工程的 `CharacterPackService.cs` Saber 覆盖。入口使用本地截图夹具和可控接管传输，无需启动回环宿主。

```powershell
Set-Location 'E:\MyWorkSpace_E\YunJianRiiChi'
$repo = (Get-Location).Path
$project = (Resolve-Path 'build/phone-test-r24/stage/unity').Path
$editor = 'D:\Unity\Lib\6000.6.4f1\Editor\Unity.exe'

$scripts = @(
    'CharacterResourceUi.cs', 'HandRevealMotion.cs', 'LobbyController.RecentOpponents.cs',
    'LobbyController.Wardrobe.cs', 'NativeAnnouncements.cs', 'NativeCallouts.cs', 'NativePanel.cs',
    'NativeReviewLayout.cs', 'NativeWinPlayback.cs', 'ResourceDownloadUi.cs', 'ResourceRoomCoordinator.cs',
    'ResultPresentation.cs', 'ReviewValidation0523.cs', 'ReviewValidation0525.cs', 'ReviewValidation0535.cs',
    'RiichiClient.cs', 'RiichiClient.Session.cs', 'RiichiClient.Spectate.cs', 'RiichiClient.TableProfiles.cs',
    'RiichiDiscardVisual.cs', 'RuntimeValidation.cs', 'TableEffects.cs', 'TableEmotes.cs',
    'TableRenderer.cs', 'WardrobeResourceUi.cs'
)
foreach ($file in $scripts) {
    Copy-Item -LiteralPath (Join-Path $repo "unity/Assets/Scripts/$file") `
        -Destination (Join-Path $project "Assets/Scripts/$file")
}
Copy-Item -LiteralPath (Join-Path $repo 'unity/Assets/Editor/SocialPreferencesReview.cs') `
    -Destination (Join-Path $project 'Assets/Editor/SocialPreferencesReview.cs')
foreach ($file in @('resource-names.otf', 'resource-names.otf.meta', 'resource-names-OFL.txt', 'resource-names-OFL.txt.meta')) {
    Copy-Item -LiteralPath (Join-Path $repo "unity/Assets/Resources/Majsoul/Font/$file") `
        -Destination (Join-Path $project "Assets/Resources/Majsoul/Font/$file")
}
foreach ($file in @('SevenFixesReview.cs', 'SpectateTableReview.cs', 'CharacterHandReview.cs', 'UiPolishR15Review.cs')) {
    Copy-Item -LiteralPath (Join-Path $repo "tests/$file") -Destination (Join-Path $project "Assets/Editor/$file")
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
foreach ($size in @('1600x900', '1600x720')) {
    $env:YUNJIAN_SEVEN_FIXES_SIZE = $size
    $env:YUNJIAN_SEVEN_FIXES_PREVIEW = Join-Path $repo "build/seven-fixes/review-$size-$stamp"
    New-Item -ItemType Directory -Force -Path $env:YUNJIAN_SEVEN_FIXES_PREVIEW | Out-Null
    $log = Join-Path $env:YUNJIAN_SEVEN_FIXES_PREVIEW 'editor.log'
    $unityArgs = @('-projectPath', ('"{0}"' -f $project),
        '-executeMethod', 'YunJian.Riichi.Editor.SevenFixesReview.Run', '-logFile', ('"{0}"' -f $log))
    $review = Start-Process -FilePath $editor -ArgumentList $unityArgs -Wait -PassThru
    $report = Join-Path $env:YUNJIAN_SEVEN_FIXES_PREVIEW 'report.json'
    if ($review.ExitCode -ne 0 -or !(Test-Path -LiteralPath $report)) {
        throw "预览失败 $size，请查 $log 和输出目录内的 failed.txt"
    }
}
```

每种尺寸输出 `3p-you0.png`、`3p-you1.png`、`3p-you2.png`、`4p-you1.png`，均含头像、手牌、牌河和副露，三麻将另有拔北。1 号视角的「AI · 1」在右，上方空，「旅人C」在左。另有房主与非房主资源弹窗、装扮预加载三张图及 `report.json`。观战及结算沿用[双比例回环命令](handoff-spectate-2026-12-03.md#claude-的双比例回环预览)。最近对战用 `RecentOpponentsReview` 的列表截图查看分隔线和滚动裁切。

## 实际验证

| 命令或检查 | 结果 |
| --- | --- |
| `node --test --test-isolation=none tests/*.test.cjs`，Node v24.21.0 | 249 通过、0 失败。日志 `build/seven-fixes/node.log`。 |
| Codex 运行时 Python `-I -B -m unittest discover -s tests -p test_character_inputs.py` | 14 通过。 |
| Codex 运行时 Python `-I build/seven-fixes/compile.py` | 复用 Unity 6000.6.4f1 的 Bee 参数和引用。Assembly-CSharp 137 个源文件，Assembly-CSharp-Editor 89 个源文件，均退出 0。后者包括新预览及受影响的 tests 编辑器脚本。日志及实际 rsp 在 `build/seven-fixes/roslyn/`。 |
| Codex 运行时 Python `-I build/seven-fixes-font-audit.py`、`-I build/seven-fixes/build-name-font.py`、`-I build/seven-fixes/visual-numbers.py` | 从本机 pip 缓存载入 fontTools。用 cmap 和 Pillow 检查字体及原图，字体字符覆盖、坐标见上。 |
| `git -c core.whitespace=cr-at-eol diff --check` | 退出 0。变更按原文件及相邻行的换行方式写入。 |
| 两份 `engine.js` SHA-256 | 各 88,997 字节，逐字节一致，摘要 `80f091d84e451320afaac0b384aacb96c03ae16ded5323773de57733752c683e`。 |
| Unity 编辑器预览、Android APK／真机联机 | 未运行。当前沙箱未启动 Unity，预览留给 Claude 在编辑器运行。 |

`DEVELOPMENT.md` 由 Claude 继续维护。本轮交付为本地文件，保留工作区原有修改和暂存状态。


## Claude 审核补充（2026-12-04 12:58）

- 第 7 项：原图竖线在上下边框处有喇叭形端头（第 0–9 行 638–672 列、第 119–128 行 644–666 列），Codex 只搬了 651–659 列主干，旧位置残留两个小三角。现整块 638–672 列用 523–557 列（边缘差最小）补平，新位置绘制主干加两端端头。见 `LobbyController.RecentOpponents.cs` 的 `DrawFriendRowFrame`。
- `tests/SevenFixesReview.cs`：牌河和计分盘朝向改为相对自家比较（牌面自带基础旋转），牌河容差放宽到 3°（出牌有约 0.5° 随机偏转）。两种比例各 88 项通过。

## 用户复查后的修正（Claude，2026-12-04 15:40）

- 资源准备：「局域网接收」改为始终高亮，没有局域网来源时也不把高亮让给 GitHub（按钮仍按可用性禁用）。`ReviewPrimaryButton` 改为只看是否高亮，`SevenFixesReview` 的房主截图改名为 `resources-host-no-lan` 并断言局域网高亮。
- 「暂用基础形象／装扮」改为「暂用默认形象／装扮」：按钮用的 `Lobby/Fonts/brush.ttf`（2011 字）没有「础」，cmap 核对过对话框其余按钮文字和「默认」都在字库里。没有改字体文件。
- 最近对战竖线：亮线中心（原图 655 列）放在三麻段位底框可见右缘（`rank_bg` 不透明到第 225/245 列）与「查看」可见左缘（`btn_small_1` 第 2 列起）的正中，设计坐标约 1007。段位底框的位置和宽度提成常量 `FriendRankX`、`FriendRankPitch`、`FriendRankWidth`。
- 暂存工程复跑：SevenFixesReview 16:9／20:9 通过，RecentOpponentsReview 两种比例各 119 项通过；Node 249、Python 14 通过。
