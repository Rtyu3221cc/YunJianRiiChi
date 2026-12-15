# 当前进度 · 0.6.54 真机反馈四项（Claude，2026-12-15 东京时间）

- 用户反馈（0.6.54 手机）：①牌谱筛选框的选择器显示错误；②终局「确认」有时点不动，只能点右上角退出；③回放、观战切换视角的按钮位置不理想（观战轮次定过「只有一个按钮时居中放在头像正下方」），切到电脑视角后桌面变成默认样子；④切页签时的「載入中」是不是真的在加载。Codex 当时在做其他任务，由 Claude 独立修改。
- 修改：①多选行改用共用的 `checkbox2`＋`check_green`，去掉日期「不限」误用的 `pop_up_calendar` 方块；②结算按钮在轮询期间不再禁用，点击先排队、等本次轮询返回后发出；`engine.js` 两份同步改为：ready 请求带 `userActive` 时跳过 AI 接管终局的 `autoTerminal` 保护，段位页显示「已确认，等待其他玩家」；③单个按钮居中在头像正下方，上座和左右侧座统一在称号下方（`TableNamePlate` 共用名牌几何），桌布、牌面、牌背改为跟随观看者（回放用本人座位录下的装扮，观战用本机选择）；④只回答未改：切页签先固定等 0.60 秒，再读几毫秒的本机索引。详见 [docs/handoff-feedback-0654-2026-12-15.md](docs/handoff-feedback-0654-2026-12-15.md)。
- 验证（Claude 实际运行）：Node 275（新增 2 条，用改动前的引擎跑会失败）、Python 14、Roslyn Runtime 151／Editor 87 退出 0；Unity 暂存工程 16:9／20:9：回放 104、观战 88、牌谱列表 468 项全部通过，网络请求 0、本机写入 0；截图逐张核对，见 `dist/previews/2026-12-15-feedback-0654/`。「轮询期间点击结算按钮」没有 Unity 用例，只做了代码路径分析。**未出 APK，Android 真机未测；未提交、未推送。**
- 第二次反馈（同日）：去掉切页签的 0.6 秒等待（切换当帧就显示卡片；进入页面时的载入未改）。终局交互改为在最后一页做选择：有段位变化时，终局排名页只有「确认(9)」，进入段位页后才选「返回大厅」或「下一局(9)」；等待其他真人时显示「等待牌友」；已确认且没有人要等时，「下一局」仍可点击。没有段位变化时，终局排名页保持原来的两个按钮。新审核 `tests/MatchEndChoiceReview.cs`：11 项通过，截图 5 张。`PaipuListReview` 16:9／20:9 各 467 项通过。终局审核第一次运行时，Unity 截图在原生层内存分配失败而崩溃（栈中没有项目代码），留下的场景备份由用户点 Delete 清掉，重跑通过。
- 下一步：用户看终局截图确认；之后按用户指示出 APK，并在真机上复验（重点是 AI 接管后终局的「下一局」）。

---
# 当前进度 · 0.6.54 源码与 APK 已发布（Claude，2026-12-12 东京时间）

- 用户要求（2026-12-12）：「出 APK 吧，我上手机测一下，然后发布到github上」。已出包；GitHub 提交、推送与 Release 按用户顺序等手机测试结果后执行，本节写入时尚未提交、推送或发布。
- 构建：`scripts/build-paipu-0654.ps1`＋`tests/Release0654Build.cs`（0.6.53 检查＋牌谱 19 张／回放 32 张原图原尺寸无 mipmap、回放三套字体），`ProjectSetup.cs` 改为 0.6.54/102；同步目录新增 `Paipu`、`Replay`、`Lobby/Fonts`。构建前暂存工程与主工程逐文件比对，仅 `engine.js`（每局盐）过期。第 1 次构建因用户电脑关机中断于 Player 编译（日志 `build/release-0.6.54/android-0.6.54-shutdown1.log`），原样重跑通过。
- 产物 `dist/yunjian-riichi-unity-0.6.54.apk`（371697218 字节），SHA256 `16262e205a805ba04c35be6cd4a771885f3863589a7b120da30f2c2071b1b600`；v1/v2、独立 v1、原证书、16 KB 对齐通过；13 组 APK 校验全部通过，新增 `scripts/verify-paipu-apk.py` 18 项（运行时标记、审核夹具未入包、engine.js 与两份源一致且含牌谱归档与盐、原图尺寸、字体入包）。构建前 Node 273、Python 14 通过。**Android 真机未测。**
- 发布（用户手机测试后指示「测过了，发布吧」）：源码提交 `2b7f3935`（445 个显式清单文件，含 0.6.46–0.6.54 全部源码、资源与 meta、测试、脚本、交接、0.6.46–0.6.54 SHA 文本及 6 个小体积最终预览目录）已推送 main；[Release unity-0.6.54](https://github.com/Rtyu3221cc/YunJianRiiChi/releases/tag/unity-0.6.54) 测试版、不设 latest，附件仅 APK，GitHub 返回 371697218 字节、uploaded、digest 与本地 SHA-256 一致；远端 main 与标签均为 `2b7f3935`。未纳入：最近对战／观战／动态皮肤各轮大体积预览、历史 SHA、旧 0.4.0／0.5.0 APK 本机删除。详见 [发布交接](docs/handoff-release-0.6.54-2026-12-12.md)。
- 下一步：按用户后续反馈继续；双机牌谱同步、前后台等细项以用户真机反馈为准。

---
<!-- disk-cleanup-1211 -->
# 磁盘清理 · E 盘工程 A 组（Claude，2026-12-11 23:50 东京时间）

- 用户批准删除「A 组」，共释放约 21.4 GB（工程原约 101 GB）：暂存工程 `build/phone-test-r24/stage/unity/Builds` 的 0.6.19–0.6.52 共 34 个 APK（保留 0.6.53）；`dist/` 中 0.5.43–0.6.21 的 11 个 `yunjian-riichi-unity-release-*.zip` 与 `yunjian-riichi-source-0.6.18-local.zip`；用 `git worktree remove` 移除已发布的 `.publish/release-worktree-0.6.45`；删除 `.publish/release-unity-0.6.45`，以及停在 0.6.32（`e9b35830`）的旧完整副本 `.publish/YunJianRiiChi`（其 17,021 个未提交／未跟踪文件逐个按 blob 摘要核对，均已在主仓库对象库中；无 stash、无未推送提交）。
- 未动：`Library/Bee`（B 组，约 11 GB）、`dist/previews` 与其余 `build/` 评审目录（C 组）、`dist/Majsoul_4.0.16_MC.apk`、`build/character-resources-all`。未运行 `clear-project-generated-cache.ps1`。

<!-- paipu-replay-current -->
# 当前进度 · 牌谱页与对局回放（Codex 实现，Claude 审核并接手，2026-12-09 东京时间）

- 用户要求：按《牌谱页面与对局回放功能.mp4》《牌谱页面进入退出.mp4》实现大厅「牌譜」与回放；最多记录 100 场，文件要小，保留当时各家角色与装扮，本机缺素材用默认代替；按标注隐藏「其他牌譜」「賽事」页签、分享与 MAKA 按钮；素材从雀魂 APK 提取。详细格式、协议、坐标与复现见 [docs/handoff-paipu-2026-12-09.md](docs/handoff-paipu-2026-12-09.md)。
- 数据（Codex 阶段一）：宿主 `engine.js`（两份逐字节一致）记录每局整副牌山＋短动作元组＋精简结算，终局封存为最近 2 场归档（随宿主快照持久化），参与对局的真人用新请求 `paipu` 领取；客户端 `PaipuStore` 每场一个 gzip（实测 4–15 KB，东风约 8 KB），上限 100 场含收藏、收藏上限 55，淘汰最旧非收藏。各座开局冻结角色、皮肤、装扮、称号、段位；只有本人显示 PT。观战与回放不领取、不写入。
- 列表页（Codex 阶段二，Claude 返工）：底栏第 4 钮进入，复用友人页转场与樱花「載入中」；總覽／段位／友人／活動（`competition`，因賽事隐藏）／收藏；收起与展开卡、本人尖头底条、大牌红字、收藏星、原版筛选项（日期快捷、本人名次、出現大和、人數）。
- 回放（Codex 阶段三，Claude 接手）：C# `PaipuReplayer` 与 Node 投影器逐帧一致；独立只读会话，控制条（牌山／局／巡／上一步／播放／下一步、局与巡列表）、牌山三段着色、切视角、听牌提示、工具列开关、收藏／设置／退出；按用户预览反馈（2026-12-09 10:21）去掉观战用扳手竖条，加载画面不显示进度条；跳转静默、正向才出动效。Codex 写完逻辑后额度耗尽；其控制条图标与加载图为自绘／AI 生成，Claude 全部换成 APK 原版素材（UI_Replay、UI_Loading 的小人围桌图——参考里的联动插画是服务器下发，不在 APK 内），并修了两处缺素材导致的崩溃／卡加载（`TableRenderer.CreateEffectStick`、`WardrobePackService` 删除 `.ok`）。
- 验证（Claude 实际运行）：Node 272、Python 14、C#/Node 回放对照 12,226 帧一致；Unity 暂存工程 `PaipuListReview` 16:9／20:9 各 467 项、`PaipuReplayReview` 16:9／20:9 各 65 项通过（回放网络请求 0、本机写入 0），固定文案逐字 `Font.HasCharacter`。完整流程预览 `dist/previews/2026-12-09-paipu-replay/牌谱与回放-完整流程预览.mp4`（43 s，1,287 帧全部解码）及对照图。**未出 APK，Android 真机未测**；真实对局终局后客户端领取牌谱只跑过 Node 协议测试。源码未暂存、提交或推送。
- 已知差异：加载画面用原版通用小人围桌图而非联动插画；筛选弹框为项目共用样式（参考无该画面）；牌桌左上「段位场 · 四人东」沿用现有简体 HUD；Codex 宿主改动未重编 JAR（宿主桥未变）。
- 第二轮反馈（2026-12-10，Claude 主导、Codex 调研与数据层）：①回放入场改用进牌桌／预览共用的 `MatchIntroduction`（立绘拼接＋「勝負」），加载未完时停在「勝負」、加载完再进牌桌，退场改为观战同款黑场淡出，删去小人围桌加载图。②修自动播放时工具栏、名牌、宝牌指示器下房间类型一闪一闪（`pendingReplayView` 未应用的那一帧把 `GUI.enabled` 置 false）。③工具栏与局／巡／牌山弹框按《回放工具栏交互细节.mp4》重做：Codex 用预制体 `CImage.asset_path` 证实原版绑定（底框 `4200/replaybox`、局卡 `chang_bg`、番种 `3950/tile1–11`、代码框 `3951/inputbox` 等，字体 2891/2893），并实现每局结算摘要、牌山代码、宿主每局盐、弹框淡入淡出与一击切换；其界面绘制改成自绘色块、拒用 APK 原图，Claude 重写全部绘制层为原版素材＋实测坐标。底框走样的根因是 `NativePanel.Slice` 用同一 border 决定屏幕角尺寸和 UV 切点，新增 `ReplaySlice` 分开处理。新增 19 张 APK 原图（SHA-256 逐一核对）。顺带修 `CharacterPackService.ValidateInstalled` 删 `.ok` 时目录不在导致整条校验中断。详见 `docs/handoff-paipu-2026-12-09.md`「第二轮用户反馈」。
- 第二轮验证（Claude 实际运行）：Node 273、Python 14、C#/Node 12,370 帧与 38 局摘要一致、两份 engine.js 一致；Roslyn Runtime 151／Editor 86 退出 0；Unity `PaipuReplayReview` 16:9／20:9 各 99 项通过（网络 0、写入 0），并排对照图 `build/paipu-reference/stage6/cmp-*.png`。编辑器多次原生崩溃于 UIElements／截图渲染（栈无项目代码），重跑通过。**未出 APK，Android 真机未测。**
- 下一步：用户看新预览视频确认；之后由用户决定是否出 APK，真机验证两台手机终局后牌谱自动出现、离线回放、缺素材回退与前后台。

<!-- release-0653-saber-v2-current -->
# 当前进度 · APK 0.6.53 与 Saber v2 角色包（Claude，2026-12-08 东京时间）

- 用户授权（2026-12-08）：出 APK 0.6.53，并重新打 Saber 包（Android、Windows 各一份）并发布。提交、推送未授权。
- Saber v2：原 v1 公开包第 2 段（人物本体）只有一页 4096 图集、导入时压到 2048，实际半分辨率；改用 `unity/Assets/CharacterPacks/Source/saber/Spine/40011003/2/` 完整三页图集（2048＋2048＋1257）。`build-plan.json` 只构建 saber（版本 2，标签 `character-resources-2026-12-saber-v2`，旧计划备份 `build/build-plan-before-saber-v2.json`）。产物 180 资产（v1 178），Windows 渲染与 Source 逐像素一致；`verify-character-packs.py --keys saber`、`sync-character-registry --check`（127 角色、500 皮肤）通过。
- 已发布：GitHub Release `character-resources-2026-12-saber-v2`（预发布、不设 latest），附件 2 个 bundle＋三份 catalog；脚本逐条核对远端大小与摘要。`packs-android.json` saber 行：28034547 字节，SHA256 `6bd5b5d10da7b69ad7eed5f12e6eddef4b940c87846937d8f96513b418dcd0fe`；`packs-windows.json`：28034545 字节，SHA256 `947ead1a39d1fd5d8bb3dd7825d331f224b6a815cbd11d197d634a3442228f46`；URL 为 `.../releases/download/character-resources-2026-12-saber-v2/saber-v2-<platform>.bundle`。已装 v1 的玩家升级 0.6.53 后需重新下载 Saber（约 28 MB）。
- 测试调整：`tests/november-content.test.cjs` 允许包版本升高，但要求新版本的 file、url、sha256 都与旧版不同（已发布文件不可覆盖），其余包仍逐字节不变。
- Saber 覆盖退役：暂存工程的 `LocalSaberPart` 覆盖行与内置 `Resources/Majsoul/Characters/Spine/40011003` 移到 `build/phone-test-r24/retired-saber-overlay-0.6.53/`（14 个文件），暂存 `Scripts` 全部换回主文件。
- 构建：`scripts/build-skin-entrance-0653.ps1`＋`tests/Release0653Build.cs`（断言不再内置 Saber 第 2 段），`ProjectSetup.cs` 改为 0.6.53/101。第 1 次在 BuildPlayer 中 D3D11 显存不足崩溃（`build/release-0.6.53/android-0.6.53-crash1.log`）；第 2 次 Gradle 守护进程 13:20 起卡死约 9 小时无输出（`android-0.6.53-gradle-hang2.log`），结束进程后第 3 次通过（Gradle 535 s，与 0.6.52 的 529 s 相当）。今后出包若 Gradle 超过约 15 分钟无进展，应用 `jstack` 查守护进程后重跑。
- 产物 `dist/yunjian-riichi-unity-0.6.53.apk`（370389594 字节，比 0.6.52 小约 8.7 MB，因去掉内置 Saber 第 2 段），SHA256 `2cbbdb04322a21c8321b7852037e168bae0a5063674b3c89b31b74be739c0b0a`；v1/v2 签名与证书一致、16 KB 对齐。12 项 APK 校验全部通过；`verify-room-feedback-apk.py` 的标记 `urgentDisplayQueue` 已随 R6 改写删除，换为 `RestoreLoadingPriority`；`verify-skin-entrance-apk.py` 新增 R6 标记、无 `LocalSaberPart`、Saber 目录行为 v2，46 项通过。Node 259、Python 14 通过（发布前运行）。
- **Android 真机未测**。源码未提交、未推送。
- 下一步：用户覆盖安装 0.6.53 后真机验证：Saber 重新下载后「命运之夜」人物清晰度（对比 `dist/previews/2026-12-08-saber-part2/`）、R6 各项（宿舍切换格子不退紫底、换装页卡面即显、预览双指缩放与拖动、内存）。源码提交与推送需用户另行批准。

<!-- skin-loading-r6-current -->
# 当前进度 · 皮肤加载卡顿、立绘被反复重载与预览双指缩放 R6（Codex 修改，Claude 审核，2026-12-08 东京时间）

- 用户反馈（APK 0.6.52 真机）：录像 `E:\MyWorkSpace_E\video\1202\切换角色之后会触发其他角色的立绘重新加载.mp4`，宿舍切换角色后右侧格子的皮肤头像先退回紫底默认头像再变回；`点击进入选皮肤页面时加载缓慢.mp4`，进换装页后默认服饰卡约 0.6–1.2 s 为空；动态预览有时人物很小，要求双指缩放；并要求排查其他涉及皮肤显示的位置。
- 诊断（Claude，Codex 核实）：旧 `TrimCache` 在 `LateUpdate` 按整包 LRU 淘汰，可见资源在 `OnGUI`（晚于 `LateUpdate`）才 Touch，永远被视为上一帧，格子里的角色包可被整包 `Unload(true)`，头像随 Spine 大图一起销毁；预算 192 MB 按 RGBA 估算，一套动态皮肤 64–128 MB，切一两次角色就超；`DisplayAsset` 单条串行低优先级队列，换装卡面排在大图与重载头像之后。
- 修复（Codex，详见 [docs/handoff-skin-entrance-2026-12-04.md](docs/handoff-skin-entrance-2026-12-04.md)「R6」）：新增 `CharacterPackService.Display.cs`，改为单资产缓存与淘汰（`Resources.UnloadAsset`），当前帧与上一帧使用的资产及 Pin 免淘汰；预算分大资产 128 MiB／头像卡面表情 64 MiB 两个软上限；F0 共用 `full` 时生成长边 ≤1024 的卡面副本，原图可单独回收；加载分小图 2、卡面 1、大图 1 个并发名额，可见项提高 `AsyncOperation.priority`；宿舍选中角色即预热全套服饰卡；宿舍和大厅左侧立绘保留上一张直到新图可画。逐处排查大厅、宿舍、换装、房间选角、桌面头像、最近对手、观战、表情、终局首位、预览层、资源页。预览：1×–3× 双指缩放（中点锚定）、放大后拖动（限位）、双击复位、Windows 滚轮与左键；取景改为待机主体及紧邻背景，「命运之夜」1× 填满约 94% 高度。
- Claude 审核修正：`tests/SkinPreviewReview.cs` 的取景入口对第 2 套起的皮肤把「进入大厅 1.2 s」截在 0 s（时钟未前进），已改为每套重置时钟并断言截图时刻为 1.2 s。
- 暂存工程同步：Saber 覆盖的 `DisplayAsset` 调用现位于 `CharacterPackService.Display.cs`（暂存版与主文件差一行）；同步脚本在 scratchpad `sync-r6.py`。（0.6.53 起 Saber 覆盖已退役，见上节。）
- 验证（Claude 实际运行）：Node 259、Python 14 通过。暂存工程 1600×900／1600×720：`SkinLoadingReview.RunBaseline`（R6 前代码）→ 同步 R6 → `SkinLoadingReview.Run`、`SkinPreviewReview.RunLoadingFraming`（修正后重跑）全部通过；R5 回归 `SkinEntranceReview.Run`、`SkinPreviewReview.Run`、`RunMissing`、`SkinCelebrateReview.Run` 两尺寸全部通过。四角色（福姬→青鸾→远坂凛→花语青）切换：常规轮淘汰 14、可见淘汰 0；大资产预算压到 1 字节的压力轮淘汰 41、可见淘汰 0、紫底回退 0。换装页卡面全部就绪（编辑器，1600×900）：394 ms／6 帧 → 203 ms／4 帧（R6 选中角色时已预热，卡面在页面淡入前就绪）。逐张看过取景、2×、拖动、宿舍格子与换装截图。预览 `dist/previews/2026-12-08-skin-loading/`（`framing-contact-sheet.png`、`r6-review-slides.mp4`）。**Android 真机未测**；编辑器读盘远快于手机，真机耗时与内存峰值待复验。
- 已随 APK 0.6.53 出包（见上节）；源码未提交、未推送。
- 下一步：见上节 0.6.53 真机验证。

<!-- skin-preview-r5-current -->
# 当前进度 · 真机缺进场特效修复与换装页动态皮肤预览 R5（Codex 修改，Claude 审核，2026-12-06 东京时间）

- 用户反馈（APK 0.6.51 覆盖安装）：录像 `E:\MyWorkSpace_E\video\1202\实机测试缺少特效.mp4` 中尤贝尔 40013103 进大厅只有 Spine 人物，缺原版约 2.0–2.4 s 的刃边星光和碎冰白闪。另要求换装页「选择服饰」右侧加放大镜预览，循环播放动态皮肤各形态，并查原版还有哪些动态皮肤效果。
- 诊断（Claude）：原版录像与尤贝尔 `greeting.mp3` 的音频互相关 0.867，真机录像 0.028，音效和 EffectRoot 同属一个附件，判定真机上附件根本没加载，而不是没画出来。编辑器审核一直从 AssetDatabase 取附件，没覆盖真机的下载→校验→Bundle 链路。最可疑根因：附件下载的剩余空间检查对 Android 根目录 `/`（系统分区）调用 `DriveInfo`，只捕获两类异常，可能报 0 或抛 `UnauthorizedAccessException` 而使后台补齐失败，失败只写日志、界面不可见。手机未接 ADB，未能用日志证实。另发现未提交的 `CharacterPackService.cs` 有 4 处中文状态字被写成 `????`，已随 0.6.51 出包。
- 修复（Codex）：新增 `ResourceStorage.FreeBytes`（Android 用 `StatFs`，0 或异常视为未知、不拦截），角色包、进场附件、装扮三处共用；附件下载中也算 pending，大厅与终局最多等 3 s；资源管理行显示「进场附件下载中／校验中／待下载／失败：原因」并可「重试附件」；失败写入 `persistentDataPath/skin-entrance-failures.jsonl`（只含角色 key、版本、阶段、错误、时间）；恢复 4 处中文。
- 预览（Codex）：`LobbyController.SkinPreview.cs`。放大镜复用原版宿舍 `sushe_enlarge_button`，80×80、距按钮 20、垂直居中，仅对已安装本体的动态皮肤显示，预览不更换服饰。全屏层四个页签循环：待机、进入大厅（greeting＋EffectRoot＋进场音效，接 1 s idle）、点击互动（click，`click2` 皮肤逐轮交替，原版为 50% 随机；接 1.5 s idle）、终局首位（R4 celebrate→一轮 celebrate_idle）。只播音效不播语音；附件缺失时只显示人物动作并提示；独立 `CharacterIllustration`，不改全局动态立绘设置。R5b 按 Spine 实际可见范围放大取景，页签改原生蓝色＋选中金角。
- 原版其他效果（Claude 查 Lua 与 73 套 Spine）：全部皮肤都有 idle／greeting／click／celebrate／celebrate_idle；6 套有 `click2`，4 套 `greeting_init`（只用于获得 UR 角色演出，本项目不涉及）。原版点大厅立绘播 click（或 click2）＋EffectRoot click＋click 音效＋`lobby_normal` 语音；我们大厅点立绘只有语音，宿舍只有 Spine click＋语音。click 音效目前只有 4 套在附件里，46 套 click、3 套 click2 缺音频，补全需新版附件（需用户批准发布）。清单见交接 R5 一节。
- 验证（Claude 实际运行）：Node 259、Python 14 通过。暂存工程（主文件＋Saber 覆盖 6 行）1600×900、1600×720 各跑 `SkinEntranceReview.Run`（关闭 AssetDatabase 捷径，本机源下载真实尤贝尔 v1 附件，注入空间查询异常与 0，110 项）、`SkinPreviewReview.Run`、`RunMissing`、`SkinCelebrateReview.Run`，R5 与 R5b 两轮全部通过；28 套 EffectRoot 皮肤四页签总览通过。逐帧看过：进入大厅 1.2 s 刃边星光、终局斩击闪光、换装页放大镜位置、静态皮肤无按钮。预览 `dist/previews/2026-12-06-skin-preview/`（`outfit-page-magnifier.png`、`ubel-preview-tabs.webp`、`r5b/`）。**Android 真机未测**，根因未经真机日志证实。
- 交接详情：[docs/handoff-skin-entrance-2026-12-04.md](docs/handoff-skin-entrance-2026-12-04.md)「R5」「R5b」。
- APK 0.6.52（用户 2026-12-07 批准出包）：`scripts/build-skin-entrance-0652.ps1`＋`tests/Release0652Build.cs`，`ProjectSetup.cs` 改为 0.6.52/100，构建脚本新增同步 `Characters/UI/sushe_enlarge_button.png`。首次构建在 BuildPlayer 中 D3D11 建贴图显存不足（8007000e）崩溃，日志存 `build/release-0.6.52/android-0.6.52-crash1.log`；原样重跑通过。产物 `dist/yunjian-riichi-unity-0.6.52.apk`（379135024 字节，SHA256 `848a30319ff1500d6a2f1fce24f5e6f24de5b299c6eda59bacc71238756bff59`），v1/v2 签名与证书一致、16 KB 对齐；12 项 APK 校验全部通过，`verify-skin-entrance-apk.py` 增加预览、`ResourceStorage`、附件状态与重试、失败日志、放大镜图标、4 条中文状态字（防 `????`）标记，36 项通过。**Android 真机未测**。未提交、未推送、未发布。
- 下一步：用户覆盖安装 0.6.52 后真机验证：尤贝尔进大厅星光与音效、资源页附件状态、换装页预览四页签；若仍缺特效，取 `skin-entrance-failures.jsonl` 定位。待用户决定：是否补大厅／宿舍点击互动，以及是否制作含 click 音效的新版附件。

<!-- skin-celebrate-r4-current -->
# 当前进度 · 动态皮肤终局首位 celebrate R4（Codex 修改，Claude 审核、发布 v2 附件并出 APK 0.6.51，2026-12-06 东京时间）

- 用户要求（附尤贝尔截图 `dist/previews/2026-12-05-skin-celebrate/reference/`）：终局结算本局首位（三麻、四麻）播放该动态皮肤的特殊动画。按原版 `UI_GameEnd`：终局立绘显示首位玩家的角色；对局模式且有角色时才 celebrate，`celebrate_delay==1` 的皮肤先 idle、到 `1.3+0.8×人数` 秒再切；首位语音在同一时刻；`celebrate` 播完接 `celebrate_idle` 循环，EffectRoot 进 celebrate 状态。段位页（`_closeRankList`）：本人首位则继续同一时间线，否则 0.15 s 淡出、0.3 s 换成本人皮肤再淡入（Claude 改回此原版行为，Codex 初版保留了首位角色）。
- 新增 `unity/Assets/Scripts/ResultCelebration.cs`，改 `ResultPresentation`、`CharacterIllustration`、`CharacterVoiceTriggers`、`SettlementAudio`、`SkinEntrance*`、`LobbyController.SkinEntrance`、`RiichiClient.Spectate`；数据 `Resources/Majsoul/SkinEntrance/celebrate-settings.json`、清单 `docs/reference/skin-entrance/celebrate-inventory.json`；脚本 `scripts/inventory-skin-celebrate.py`、`skin-celebrate-spine.cs`、`export-skin-entrance.py --celebrate-v2 --fetch-audio`；测试 `tests/SkinCelebrateReview.cs`、`tests/skin-celebrate.test.cjs`。逐皮肤表见 [交接](docs/handoff-skin-entrance-2026-12-04.md)「R4 · 终局 celebrate」。
- 附件：37 个角色缺 celebrate 事件音效或 EffectRoot celebrate 状态，候选 v2 附件 `build/skin-entrance/candidate-v2/`（每平台 37 个，48 条 MP3；一姬音效走 Resources），其余角色沿用 v1。`finalize`、`sync-character-registry --check --entrance-dir`、`inventory-skin-celebrate.py --verify-candidate` 均通过；2026-12-06 已发布并合入（见下）。
- 验证（Claude 实际运行）：Node 257、Python 14 通过；`SkinCelebrateReview.Run` 1600×900／1600×720 均通过（尤贝尔四麻／三麻、本人首位进段位页、他人首位进段位页、延迟皮肤 v2、静态皮肤、关闭动态立绘、未安装回退、观战无 celebrate），现覆盖完整一轮 `celebrate_idle`；28 套 EffectRoot 终局总览全部通过（编辑器单次连跑 19 套后核显内存不足崩溃，测试新增 `YUNJIAN_SKIN_CELEBRATE_FROM` 分两段跑）。预览：[对照图](dist/previews/2026-12-05-skin-celebrate/ubel-reference-vs-ours.png)、[28 套总览](dist/previews/2026-12-05-skin-celebrate/all-28-effects-overview.png)、[尤贝尔三麻动图](dist/previews/2026-12-05-skin-celebrate/ubel-three-first-place.webp)。**未出 APK，Android 真机未测**；源码未暂存、提交或推送。
- 已知差异：与用户截图相比，本工程尤贝尔整体约偏左 60 px（1600 宽）、略大，坐姿也不完全一致；B2 位置、spine pivot（2446/2802）与宽度 5003 均与原版数据一致，单张截图无法区分是动画时刻还是取景差异，需参考录像判定。预览画面底部「连接中断」提示是离线夹具的提示，不是本功能。
- 发布与合入：用户明确批准「发布并合入，然后出APK」。`character-packs.py stage/publish/verify --kind entrance --build-root build/skin-entrance/candidate-v2`：74 个附件先上草稿逐个核对大小与 SHA-256，再公开为预发布 [character-entrance-2026-12-v2](https://github.com/Rtyu3221cc/YunJianRiiChi/releases/tag/character-entrance-2026-12-v2)（未设 latest，v1 发布不动）。`verify`/`merge-entrance` 读取 `candidate/`，故把原地生成的两份目录逐字节复制到 `candidate-v2/candidate/`。`merge-entrance` 后两份 `packs-*.json` 仅 37 条 `entrance` 变为 v2，其余 4 条 v1 与 127 个角色其它字段不变；合入前副本 `build/skin-entrance/pre-v2-packs-*.json`，日志 `build/skin-entrance/github-v2-*.log`。`tests/skin-celebrate.test.cjs` 改为按合入后状态校验。
- R4 导入只写进了暂存工程：一姬 400107 的 `Entrance.asset` 与 `celebrate.mp3`(+meta) 已复制回主工程 `Resources/Majsoul/SkinEntrance/400107/`，否则构建脚本会用旧文件覆盖。
- **APK 0.6.51 / 99**（本地手机测试包）：`scripts/build-skin-entrance-0651.ps1`（编辑器步骤 `tests/Release0651Build.cs`，另查 celebrate-settings），产物 `dist/yunjian-riichi-unity-0.6.51.apk`（379114544 字节，SHA256 `4aefc19bc990ba73b6c6e3be666725a9bb87c87406f8067af04dd87ec794a276`）。Build Result: Success；v1/v2、独立 v1、原证书、16 KB 对齐通过；12 份 APK 检查全部通过（进场 22 项，`verify-skin-entrance-apk.py` 新增 `ResultCelebration`/`BeginCelebration` 标记，并按版本校验 v1/v2 发布地址、v2 恰为 37）。Node 257、Python 14、`sync-character-registry --check` 通过。**Android 真机未测**；未发布 APK，源码未暂存、提交或推送。C 盘剩约 31 GB。
- 下一步：手机覆盖安装 0.6.51，验证启动时把 37 个角色的进场附件更新到 v2、终局首位 celebrate 画面与音效（三麻／四麻、段位页换回本人）；如有终局参考录像再对齐尤贝尔位置。源码提交需用户另行批准。

---
<!-- skin-entrance-current -->
# 当前进度 · 动态皮肤进入大厅进场效果（Codex 修改，Claude 审核、发布附件并出 APK 0.6.50，2026-12-05 16:36 东京时间）

- 参考视频 `E:\MyWorkSpace_E\video\1202\动态皮肤进入大厅时的效果.mp4`（尤贝尔 40013103）。进场由三部分组成：大厅出现即从第 0 帧无混合播放 spine `greeting`（三角揭幕→特写→全身），原版 3D 层 `EffectRoot` 的 greeting 状态（亮星、边缘光线、白闪），以及 spine 事件触发的 `audio/skin/` 音效。登录语音沿用原逻辑。
- 按用户指出「效果与皮肤绑定」逐皮肤核对 73 套动态皮肤（[清单](docs/reference/skin-entrance/skin-inventory.json)）：73 套都有 greeting，51 套有 greeting 音效（按原表解析路径，含菲伦、休塔尔克与骨骼不一致的项），28 套有 EffectRoot（5 套内嵌在 exportroot）。原版资源来自当前 DXT 清单与 R10 缓存，来源和摘要见 [provenance](docs/reference/skin-entrance/provenance.json)。
- 下载：进场资源作为每个角色的独立附件 `<key>-entrance-v1-<platform>.bundle`（41 个／平台，约 40 MB），与角色本体在同一下载任务里下载；不改已发布角色包（换版本会让老用户的已安装判断失效）。每次启动检查已安装角色，附件缺失或摘要不符时后台从 GitHub 补齐，下次进大厅生效；一姬的音效放在 APK 内 Resources。2026-12-04 17:40 用户明确批准「Publish and merge」：已发布 GitHub 预发布 [character-entrance-2026-12](https://github.com/Rtyu3221cc/YunJianRiiChi/releases/tag/character-entrance-2026-12)（82 个附件，草稿上传后逐个核对大小与摘要再公开，`verify` 通过，未设为 latest），并用 `merge-entrance` 合入 `CharacterDirectory/packs-android.json`、`packs-windows.json`：仅新增 41 条 `entrance` 字段，127 个角色包原有 URL／摘要逐项不变。日志在 `build/skin-entrance/github-*.log`。
- Claude 在运行中修了导入器三处（RectTransform 误判、纹理被升级为 Cube、子发射器残留条目）；R1 白闪过强、重试路径同名 Bundle 冲突、R2 亚丝娜／莉法海面盖住角色均已由 Codex 修正并复核。详细实现、分层依据与复现命令见 [交接](docs/handoff-skin-entrance-2026-12-04.md)。
- 验证（Claude 实际运行）：Node 255、Python 14 通过；暂存工程导入 51 套、Windows／Android 附件各 41 个构建通过，候选目录 `--check` 通过；尤贝尔大厅预览 16:9／20:9 各 87/87（含启动补齐、损坏文件、传输失败、模拟重启、静态皮肤、关闭动态立绘）；28 套 EffectRoot 逐套截图无 shader 错误、无缺贴图，idle 均不遮挡角色。对照图在 [预览目录](dist/previews/2026-12-04-skin-entrance/)。附件已发布并合入客户端目录（见上）；**未出 APK，Android 真机未测**；源码未暂存、提交或推送。合入后 Node 255、Python 14、`sync-character-registry --check` 重新通过，暂存工程目录同步。Unity 生成的进场素材（161 MB）已同步到主工程 `unity/Assets/CharacterPacks/Source/*/Entrance/`（该目录被本机 git exclude 排除，可由导出／导入流程重建）。暂存工程 Saber 覆盖保留。
- 已知差异：Unity 比参考早约 4 帧（67 ms）；大厅招牌飞入比参考早约 0.2 s（既有大厅动画，本轮未改）；Archer 133 条、菲伦 18 条、爱丽莎 2 条原版材质曲线找不到绑定节点。
- 2026-12-05 16:36 用户批准「Build the APK」，Claude 出本地手机测试包 **0.6.50 / 98**：`scripts/build-skin-entrance-0650.ps1`（编辑器步骤 `tests/Release0650Build.cs`，新增 `scripts/verify-skin-entrance-apk.py`），产物 `dist/yunjian-riichi-unity-0.6.50.apk`（378958605 字节，SHA256 `3e7a78fcf9850732656da2fd8acb9b72b2a6902122f41806bd8a1c5b814427ef`）。含 0.6.49 之后的手机反馈七项、宿舍四处小修和进场效果（合并后的两份目录、合成 shader、一姬内置音效）。v1/v2、独立 v1、原证书、16 KB 对齐通过，12 份 APK 检查全部通过（进场 20 项）。`verify-ui-polish-apk.py` 的 `ScoreSlot`/`Physical` 标记已随七项修改换成 `PhysicalSeat`/`ScoreRect`。Node 255、Python 14 通过。**Android 真机未测**；未发布 APK，源码未暂存、提交或推送。C 盘剩 30.2 GB，未清 Gradle 缓存。
- 下一步：手机覆盖安装 0.6.50，验证老用户启动补齐进场附件、动态皮肤进场画面与音效，以及七项／宿舍修改；源码提交需用户另行批准。

---
<!-- skin-entrance-r3-current -->
# 当前进度 · 动态皮肤进场 R3（Codex，2026-12-04 17:06 东京时间）

- Claude 已验证 R2 两平台各 41 个附件、候选目录、尤贝尔两种比例各 87 项及 28 套拼图。R3 按原 Spine 材质队列和实际 `parts` 给 28 套的 2,750 个渲染器分段。亚丝娜、莉法的海面分别有 20、48 个渲染器移到 Spine 后方。尤贝尔沿用 R2 已审核的前景合成。
- 子发射器在导出时拆出绑定，组件 JSON 不再写入零引用条目。逐套审核增加同帧 `<id>-spine.png` 和 JSON 分段计数。
- Node 255、Python 14 通过，Runtime／Editor Roslyn 均退出 0。下一步由 Claude 在暂存工程导入、重建附件并比较 R3 拼图。R3 Unity 和真机待验证，未提交、发布、改公开目录或出 APK。 [R3 交接及分段表](docs/handoff-skin-entrance-2026-12-04.md#r3--2026-12-04-东京时间)

---

<!-- skin-entrance-r2-current -->
# 当前进度 · 动态皮肤进场 R2（Codex，2026-12-04 16:31 东京时间）

- 已核对 73 套动态皮肤，导出 28 套 EffectRoot（5 套内嵌）、51 条 greeting 音效及 R1 的 8 条 click／celebrate。候选为每平台 41 个角色附件，一姬 400107 走 Resources。来源记录实收字节数、SHA-256、容器地址及 pathID。
- 已修正原 shader 的遮罩与 alpha 运算顺序、尤贝尔高亮和 Canvas 缩放。产品替换前卸载同角色的进场 Bundle，并清理损坏的旧文件及收据。测试增加模拟重启、同进程重试、31 张密集帧和 28 套效果拼图。保留大厅招牌时序和暂存版 Saber 覆盖。
- Node 253、Python 14 通过，Runtime／Editor 的 Roslyn 编译均退出 0。R2 Unity 导入、两平台附件构建、finalize、候选目录核验和预览由 Claude 按交接顺序运行。Android 真机未测。本轮无 APK、公开目录修改、提交、推送或发布。 [R2 交接与覆盖表](docs/handoff-skin-entrance-2026-12-04.md#r2--2026-12-04-东京时间)

---

<!-- seven-fixes-current -->
# 当前进度 · 手机反馈七项（Codex 修改，Claude 审核通过，2026-12-04 12:58 东京时间）

- AI接管：原按钮在任何请求（含 0.65 s 轮询）进行中都被禁用，非房主经 Wi‑Fi 轮询更久，点击常被吞掉。现在点击立即记录目标并单独发送，旧轮询结果作废，出牌等命令结束后优先发送（`RiichiClient.Session.cs`、`RiichiClient.cs`）。真人托管固定用「普通」策略，与房间电脑难度无关（引擎第 433 行，未改）。
- 三麻座位改为固定椅子模型：方位 = (座位 − 自己 + 4) % 4，空椅子在座位 0／1／2 视角分别位于左／上／右；牌桌、头像、计分盘、拔北、喊话、结算卡等统一走 `TableRenderer.PhysicalSeat`。四麻映射不变。逐处审查见 [交接](docs/handoff-seven-fixes-2026-12-04.md)。
- 装扮列表把资源目录声明的默认项排第一；开局资源准备改为「局域网接收」排第一且始终高亮（无局域网来源时也不让给 GitHub）、按钮统一 320×72，「暂用基础形象／装扮」改为「暂用默认形象／装扮」（按钮毛笔字体没有「础」字，其余字都有）；资源名称整行改用新子集字体 `Majsoul/Font/resource-names.otf`（取自本机 Blender 自带 OFL 版 Noto Sans CJK SC，987 字，附 OFL 授权），解决「喰」「辻」及韩文装扮名回退字体。
- 最近对战竖线放在三麻段位底框可见右缘与「查看」可见左缘的正中（2026-12-04 15:40 按用户反馈再调）：Codex 只搬了竖线主干，Claude 补搬上下边框的喇叭形端头，旧位置用最匹配的 523–557 列补平（`LobbyController.RecentOpponents.cs`）。Claude 另修了 `tests/SevenFixesReview.cs` 的方位断言（改为相对自家朝向、牌河容差 3°）。
- 验证（Claude 实际运行）：Node 249、Python 14、diff --check 通过；暂存工程 SevenFixesReview 16:9／20:9 通过（含「局域网始终高亮」断言），最近对战回归 119 项（两种比例）通过；DormFixReview 上一轮通过、本轮未涉及。截图在 [预览目录](dist/previews/2026-12-04-seven-fixes/)。**未出 APK，Android 真机／双机未测**（AI接管的实际网络时序、三麻多机视角需真机确认）。未暂存、提交或推送；暂存工程 Saber 覆盖摘要不变。

---
<!-- dorm-fixes-current -->
# 当前进度 · 宿舍与资料卡四处小修（Codex 修改，Claude 审核通过，2026-12-04 11:35 东京时间）

- 角色下载弹窗只留「取消」「下载」并居中；有选用回调时（宿舍点未下载卡）下载完成后切到该角色浏览，否则按原逻辑定位资源列表。装扮弹窗未改（`CharacterResourceUi.cs`，测试 ID 统一为 `resource-prompt-download`）。
- 宿舍进入时浏览角色重置为出战雀士，发光框随之落在出战卡；出战卡右上叠加原版 `using_1` 竖灯笼，浏览其他角色时灯笼保留（`LobbyController.Dorm.cs`、`PreviewDorm` 调整顺序）。
- 切换雀士面板皮肤名改用角色名书法字体；Codex 核对 500 套皮肤 462 个字符无缺字。Claude 另加单行适配：唯一超宽的「鲁鲁修·兰佩洛基的初始形象」（364>357）自动缩字号（`LobbyController.RoleSelection.cs`）。
- 玩家信息立绘黑线：非整数缩放下相邻裁切组分别取整留 1 物理像素缝，现按物理像素对齐裁切边界（`LobbyController.PlayerInfo.cs`）。3120×1440 修正前第 1332、1336 行为暗缝，修正后与画面一致；16:9／20:9／3120×1440 扫描均无缝。
- 验证（Claude 实际运行）：Node 249、Python 14 通过；暂存工程 Unity 预览 `tests/DormFixReview.cs` 三种分辨率各 11 项通过。截图在 [预览目录](dist/previews/2026-12-04-dorm-fixes/)。按用户要求未出 APK，Android 真机未测；未暂存、提交或推送。暂存工程 Saber 覆盖摘要不变。Codex 留下沙箱删不掉的空临时目录 `build/ui-compile-zoe1k8_0`（在已忽略的 build/ 下）。

---
<!-- spectate-current -->
# 当前进度 · 观战系统（Codex 实现，Claude 审核通过，2026-12-03 19:50 东京时间）

- 按用户要求与《进入观战界面》《进入观战对局》《观战中视角切换，玩家信息查询》实现：大厅「观战」页列出局域网内进行中对局与准备中房间（只保留「只查看准备的房间」开关，准备房标「準備中 x/n」，点击即加入）；房间高级设置新增「观战设置」无延迟／2分钟／5分钟／禁止观战，默认无延迟，有延迟时弹原版倒计时框；观战牌桌无进度条，支持头像「信息／切换视角」、听牌提示开关、设置与退出、只读结算；正常对局可点其他真人头像查看资料卡（AI 除外）。协议、快照预算与素材来源见[交接](docs/handoff-spectate-2026-12-03.md)。
- 用户追加两项由 Claude 修改：只有信息按钮时居中显示在头像正下方（自家底部座位无空间，居中在头像上方）；听牌提示开关及文字缩小 15%（`RiichiClient.TableProfiles.cs`、`RiichiClient.Spectate.cs`）。Claude 另修了 `tests/SpectateTableReview.cs` 冻结时钟导致列表不绘制的测试问题。
- 验证（Claude 实际运行）：Node 249、Python 14 通过；Unity 暂存工程观战列表 16:9／20:9 各 34 项、观战牌桌（回环真实引擎）各 85 项、友人页回归 119 项、R17 回归 193 项通过。截图与对照短片在 [预览目录](dist/previews/2026-12-03-spectate/README.md)。Android 宿主 JAR 已重编但 **Android 真机／双机未测**（UDP 列表、前后台、延迟内存需真机确认）。
- 2026-12-03 21:40 东京时间 Claude 出本地手机测试包 0.6.49（版本代码 97）：`scripts/build-spectate-0649.ps1`（编辑器步骤 `tests/Release0649Build.cs`，新增 `scripts/verify-spectate-apk.py`），产物 `dist/yunjian-riichi-unity-0.6.49.apk`（378421456 字节，SHA256 `b64676b0578c049e51733807ce6ca5b615cbf62a7ac5ca9c94b3a344685343b4`），v1/v2 签名与 16 KB 对齐通过，11 份 APK 检查（含观战 17 项）全部通过。未做真机测试，未发布、暂存、提交或推送。Saber 暂存覆盖保持不变。C 盘剩 33.8 GB，按用户意见本次不清 Gradle 缓存（低于约 20 GB 再清）。

---

<!-- recent-opponents-transition -->
# 当前进度 · 友人界面进入／退出转场（Claude，2026-12-03 14:52 东京时间）

- 用户指出缺少进入、退出友人界面的过渡。Claude 按 `友人界面参考.mp4` 逐帧测定后实现（`LobbyController.cs`、`LobbyController.RecentOpponents.cs`）：大厅按原版 `out` 补间退场、场次牌 0.16 s 收起，0.18 s 后页面淡入、庭院交叉淡化为室内；返回时页面淡出，大厅完整入场，室内淡出到庭院。数值与已知差异见 [交接](docs/handoff-recent-opponents-2026-12-02.md) 的「进入／退出转场」一节。
- 验证：Unity 暂存工程 16:9、20:9 各 119 项通过（新增转场检查），R17 回归 193 项、Node 235 项通过。对照图与短片在 `dist/previews/2026-12-02-recent-opponents/转场/`。
- APK 0.6.48 不含此改动，需要时重新出包。Android 真机未测。未暂存、提交或推送。

---

<!-- recent-opponents-apk-0648 -->
# 当前进度 · 0.6.48 / 96 手机测试包（Claude，2026-12-03 东京时间）

- 用户要求「打个APK包」做手机测试。本机 APK [dist/yunjian-riichi-unity-0.6.48.apk](dist/yunjian-riichi-unity-0.6.48.apk)，378,224,566 字节，SHA-256 `826623ff7482f1516d8be40cc77686b9f2c8b9be6fa089c3247c0031c797d3ae`。包含最近对战玩家（QA-R1 后）及此前 R17 全部改动。
- 构建入口 `scripts/build-recent-opponents-0648.ps1`（沿用 0.6.47 流程，新增 `tests/Release0648Build.cs`、`scripts/verify-recent-opponents-apk.py`）。v1／v2、独立 v1、原证书、16 KB 对齐通过；既有九组实际包内容检查及最近对战 17 项检查通过。日志在 `build/release-0.6.48/`。
- 版本 `ProjectSetup.cs`／`ProjectSettings.asset` 改为 0.6.48／96。Android 真机／双机未测。未暂存、提交、推送或发布。C 盘 Gradle transforms 仅剩本次构建的 1.6 GB，无旧构建残留可清。
- 手机测试重点：两台手机同房间打完一局后，双方大厅「友人」列表互相出现；查看友人卡数据、设置／清空备注、删除；字体与参考一致。

---

<!-- recent-opponents-current -->
# 当前进度 · 最近对战玩家 QA-R1（Codex 修改，Claude 审核通过，2026-12-03 东京时间）

- 四个画面使用 APK 繁体毛笔和方正正中黑，名字、时间及输入使用原版 SimHei。列表恢复原模板头像比例和细边框，装备框覆盖在头像上。7–29 天按星期显示，备注输入只绘制原版输入框底图。
- 已保留 Claude 审核的查看位置、深色遮罩、备注错误清除逻辑和滚动检查。友人卡仍隐藏成就与举报，列表保留备注优先显示。
- QA-R1 运行 Node 235、Python 14，Roslyn Runtime／Editor 编译退出 0，字库静态检查 180 条无缺字。逐张查看了 `build/recent-opponents/qa-r1/after/` 的离屏对照。删记录窗缺原版参考帧，备有旧 Unity 画面和参考确认按钮两组对照。
- Claude 审核：按参考视频逐屏对照（[对照图](dist/previews/2026-12-02-recent-opponents/对照/)），另修两处——删除确认框背景右侧内缩改为原版的 21.7／17，`LobbyController.Slice` 九宫格边界按物理像素对齐（同 `NativePanel.Slice`），消除弹窗内 1px 透底缝；并把 Codex 误改成全 LF 的本文件换行按 HEAD 恢复。
- 验证（Claude 实际运行）：Unity 暂存工程 16:9／20:9 各 111 项通过（含 74 条文案逐字 `Font.HasCharacter`），R17 回归 193 项通过。截图与短片已更新在 [预览目录](dist/previews/2026-12-02-recent-opponents/README.md)。Android 真机未测。未出 APK、Git 暂存、提交或推送。 [交接与复现](docs/handoff-recent-opponents-2026-12-02.md#qa-r12026-12-03-0025-东京时间)

---

<!-- right-style-r17-current -->
# 当前进度：按右图恢复原版装扮样式 R17（Codex，2026-11-27 00:47 东京时间）

- 最新右图要求取代R16样式解释。宿舍与房间复用原版节点：1581×889.6内容框、旁侧原尺寸滚动分页、140图标／163间距、金色使用／使用中、绿色勾；预设名称继续只读。R16历史交接保留，当前以R17为准。
- 添加电脑不闪灰的请求分类、Hit与排队改选代码完全保留；两种比例193+193=386项Unity／回环HTTP通过，等待时按钮25帧摘要一致，开局准备正确灰色。Python14通过；JS未变，Node未重跑。
- 本地APK **0.6.47 / 95**，373,562,378字节，SHA-256 `9b13c7aeac62585bcaa2b8c9968852fa7f824e84f21a8dc102450596c27f1fe6`。实际包九组内容检查、v1／v2、独立API23 v1、原证书与16KB对齐通过。 Android真机／双机未测。
- [右图对照、36秒实景预览及截图](dist/previews/2026-11-27-right-style-r17/README.md)；[实现与复现交接](docs/handoff-right-style-r17-2026-11-27.md)；[全部证据](docs/reference/right-style-r17/verification.json)。本轮未暂存／提交／推送或修改Release，保留原包、既有变更、两份旧APK删除及Saber覆盖。
- 下一步手机覆盖安装0.6.47，触控滚动、连续添加／移除电脑、改选排队及双机同步确认。

---

<!-- publish-0645-current -->
# 当前进度：0.6.45源码与APK已发布（Codex，2026-11-25 01:39 东京时间）

- 用户本次明确要求“上传至GITHUB包括安装包发布在release里”，授权提交并推送R12–R15代码到main及公开APK；本次授权取代此前暂不上传的限制。
- [unity-0.6.45测试版Release](https://github.com/Rtyu3221cc/YunJianRiiChi/releases/tag/unity-0.6.45)已公开，功能源码／标签提交`30ec71deaeaa56efe5884b41d4e57419fac5e409`，345个显式清单文件已推送。随后仅补充发布结果文档，最终main以`git log -1`为准。
- APK0.6.45 / 93，373,566,474字节，SHA-256`15dfcb0bf52cea1f5e4ec6b2872afba3c08f5ba17e9572390b6f6c0b00bf73a1`；GitHub附件大小和digest匹配，远端提交／标签／README已核对，未重新下载已上传附件。
- 发布副本Node227／Python14通过；既有R15 Unity903及APK七组内容、v1/v2／独立API23 v1／原证书／16KB对齐通过。Android真机／双机仍未测。
- Release附件仅APK，校验、预览和交接随源码；保留两份旧APK删除、未选历史产物和旧发布副本，没有重发资源包。详细记录见[发布交接](docs/handoff-release-0.6.45-2026-11-25.md)。下一步手机覆盖安装和双机同步验证。

---

<!-- ui-polish-r15-current -->
# 当前进度：名字、装扮统一与三麻结算 R15（Codex，2026-11-25 00:34 东京时间）

- 本地 **0.6.45 / 93** 已生成，373,566,474字节，SHA-256 `15dfcb0bf52cea1f5e4ec6b2872afba3c08f5ba17e9572390b6f6c0b00bf73a1`。v1／v2、独立API23 v1、原证书、16KB对齐和七组实际包内容核验通过，Android真机／双机未测。
- 准备页角色名字复用宿舍逐字居中，增加上下边距，长名字自适应字号和字距；两种比例遍历全部127角色。装扮页共享预设分页、只读名称、灰色使用中、143方形图标／178×182间距、左标题与右预览按钮，保留现有预设和房间同步。
- 三麻点数卡与箭头改用实际牌桌物理方位：自家0、对家2、上家3；覆盖三／四麻全部视角的荣和／自摸／流局。
- 最终Unity两比例435+435、缓存／按钮回归33、Python14通过；Node227沿用未变引擎输入的既有验证。[两支预览与同尺度对比](dist/previews/2026-11-25-ui-polish-r15/README.md)共840帧完整解码。详情及复现见[R15交接](docs/handoff-ui-polish-r15-2026-11-25.md)。
- 用户要求代码先不上传GitHub；未暂存、提交、推送或公开APK，保留此前本地改动。下一步手机触控／三麻实际对局与双机同步验证。

---

<!-- botroom-r13-r14-current -->
# 当前进度：电脑难度与房间加载反馈（Codex，2026-11-24 16:00 东京时间）

- 本地 **0.6.44 / 92** 已生成，373,566,474 字节，SHA-256 `9a25a67fb8c272ee46d24e57f826388a89affb0061abe6bd4049ab213c2505f7`；v1／v2、独立 API23 v1、原证书、16 KB 对齐和六组实际 APK 内容检查通过。Android 真机与双机未测。
- 高级设置新增原版“电脑”与简单／普通两档，电脑固定初心3星／雀士3星；两档使用本地基本策略／可见牌进张和防守，原版客户端没有提供可直接移植的服务端决策模型。新房间默认简单，旧存档保留普通策略，真人托管段位不变。
- 修复后台轮询引起装扮按钮灰／金闪烁；轮询中的外观改选会在结束后合并发送，进入准备时取消过期队列。启动遮罩预热当前及上次房间卡／装扮 UI，保护可见资源，按大小／时间／摘要复用未变角色包的校验记录。
- Node 227／Python 14；最终 Unity 电脑 UI 63、缓存三场景 97，实际创建请求 4／4 通过。重启复用4包，只有变更的1包重新校验；[两支预览](dist/previews/2026-11-24-bot-room-r13-r14/README.md)共880帧已完整解码。
- 用户要求代码先不上传 GitHub；未暂存、提交、推送或公开 APK，保留 R12 及既有改动。详细实现、来源、证据、限制与手机下一步见 [R13/R14 交接](docs/handoff-bot-room-r13-r14-2026-11-24.md)。缓存工程 Saber 覆盖已独立合入本轮改动，摘要见交接及构建脚本，不能用主文件覆盖。

---

<!-- room-feedback-r12-current -->
# 当前进度：玩家与房间反馈 R12（Codex，2026-11-24 11:15 东京时间）

- 已接入尤贝尔原版专属手型（四方向／20 动作），修正头像名称压框、自己称号重复缩小及准备页旧繁体默认素材，补上四风连打等途中流局提示。
- 准备页可在房间内切换角色、皮肤和装扮预设／物品；使用原版 UI_ChangeDeco 资源与布局、全角色契约底板和 UR 契约边框，并按用户要求把房主标记移到右上。视频中的随机装扮池尚未新增，不能记为已实现。
- 已更新原版 CHS 书法字库并统一房间／宿舍姓名入口，修正“伦／尤／泠”混排；覆盖全部 127 名角色、263 个姓名字符。
- 大厅选择即预热，立绘优先于缩略图；按角色失效动态缓存并保留旧立绘过渡。真实包本机编辑器实测静态约 0.12s、动态约 0.43s，非手机耗时。
- Node 217／Python 14、Unity 实景 200／真实包 9／宽屏 13 通过；[四支最终预览](dist/previews/2026-11-24-room-feedback-r12/README.md)共 1500 帧，全帧解码并复看。
- 本地 APK **0.6.43 / 91** 已生成：373,533,612 字节，SHA-256 `44bed8fdf71450a2dac9dfe92e5fd4bb1d21eb40e1e4bc3e048e25630161308f`。五项实际包内容检查及签名检查通过；Android 真机未测。
- 用户明确要求本轮代码暂不上传 GitHub；未提交／推送或公开 APK，保留原有工作区状态。细节、原版依据、复现、限制与下一步见 [R12 交接](docs/handoff-room-feedback-r12-2026-11-24.md)。

---

# 当前提交：R8–R11 源码已同步 GitHub（Codex，2026-11-24 00:53 东京时间）

- 用户于 2026-11-24 明确要求“将代码提交至GitHub”，授权本轮提交并推送当前 main。源代码提交 [`4d46a74`](https://github.com/Rtyu3221cc/YunJianRiiChi/commit/4d46a74da88583dd734bf747d9896229b2323a2c) 已推送，GitHub 连接器已核对远端 main 和完整提交树与本地一致；包含本次交接补充的最终 HEAD 以 `git log -1` 为准。
- 源码提交共 2,087 个文件，包含尚未推送的 R8–R11 源码、必要资源／.meta、目录、原版依据、测试、交接及对应最终预览。未纳入旧 APK 本机删除、历史未选产物和本机缓存，暂存区在提交后清空。
- 本次重新运行 Node 217／Python 14 全部通过；昨日 Unity 实景 266／真实包 1552、0.6.42 APK 签名和内容检查沿用未变输入的已完成证据。Android 真机未测。
- 本地 APK **0.6.42 / 90**，SHA-256 `8869c323d9bdb40b21027a61393e50574e2b1ba1767ab6b49f4a5ceebed4d229`。本次只同步源码，没有公开 APK、创建程序 Release 或重新发布／下载可选资源。
- 详细范围与验证见 [源码同步交接](docs/handoff-source-submit-2026-11-24.md)。下一步先按 R11 清单验证手机覆盖安装、实际 GPU 效果和双机同步；公开 APK 另按用户后续指令执行。

---

# 当前进度：六项视觉反馈 R11（Codex，2026-11-23 23:21 东京时间）

- 已修正五款立直棒压暗、喵星棒过小、段位辉光错位、联动四套动态构图及他家花田材质排序；均对照原 APK／官方原生配置。旧公开包可直接复用，不必重新下载，没有修改下载 URL 或摘要。
- 四支专项预览已输出并全帧解码（共 1400 帧），见 [预览索引](dist/previews/2026-11-23-visual-feedback-r11/README.md)；修正前后／四座位同帧对比均已复看。R10 预览仅为历史。
- Node 217、Python 14、Unity 实景 266、真实资源包 1552 项通过；65 款棒／260 方向、花田 54 层原队列覆盖。详细源数据、复现、限制见 [R11 交接](docs/handoff-visual-feedback-r11-2026-11-23.md)。
- 本地 APK **0.6.42 / 90**：370,603,388 字节，SHA-256 `8869c323d9bdb40b21027a61393e50574e2b1ba1767ab6b49f4a5ceebed4d229`。四项内容核验及 v1／v2、独立 API23 v1、原证书／16 KB 对齐通过；Android 真机未测。
- 沿用 main，保留 R8–R10 和既有改动；未提交、推送、公开 APK 或重新发布资源。Saber 暂存覆盖摘要保持不变。下一步手机覆盖安装并验证实际 GPU 效果、动态皮肤构图和下载缓存复用。

---

# 当前进度：段位结算、立直棒与 11 月联动 R10（Codex，2026-11-23 09:11 东京时间）

- 段位独立积分页、大厅小徽章三／四麻切换与友人场积分已实现。四方向棒位按原版灰槽校准，修复夹心猫团子／猫神剑玉棒体被误判为影子；65 款历史棒与新法杖均已复验。
- 芙莉莲、菲伦、休塔尔克、尤贝尔与泠星共 5 角色／14 皮肤（4 动态）、675 语音、64 表情，联动六件装扮及两首 BGM 已接入。角色与装扮的 11 月 GitHub 资源 Release 均已公开，按附件摘要验证；旧公开包保持不变。用户已明确授权本轮资源同步与发布。
- Node 217、Python 12、Unity 段位／棒位 1170、实际角色包 947、实际装扮包 561、新内容录像 35 项通过。三支最终视频全帧解码并复看，见 [预览目录](dist/previews/2026-11-23-rank-stick-r10/) 与 [详细交接](docs/handoff-rank-stick-november-r10-2026-11-23.md)。
- APK **0.6.41 / 89**：已构建，370,599,198 字节；SHA-256 `5d8769f6654cecbf22ca2a417e5e568aee9da30ccfebf86b61237bc918734f64`。 包含 R8／R9／R10；新角色与完整装扮仍需在资源管理中下载。Android 真机未测。
- 沿用 main，未提交／推送本轮源码，未公开 APK。保留既有改动和旧 APK 删除状态；缓存工程 Saber 覆盖摘要保持不变。下一步进行手机覆盖安装、下载、四方向 GPU 效果与双机同步验证；源码提交须后续明确指令。

---

# 当前补充：称号簿滚动与绿色勾 R9（Codex，2026-11-22 20:45 东京时间）

- 称号簿保留滚轮／上下拖动，改用现有 NativeScroll 完整处理按下、拖动、松手；拖动超出列表区域仍可继续，松手事件被消费以防误选称号。编辑器确认能滚到底并返回顶部。
- 资源准备的完成标记直接复用皮肤选择页 `Majsoul/Characters/UI/skin_using` 原图，取代误用的金色 `mark_selected`；原图、GUID 和比例保持不变。
- 本轮定向 Unity 检查 19 项通过，并检查实际截图中 3 个完成标记均为绿色。[首尾滚动截图](dist/previews/2026-11-22-title-scroll-r9/称号簿-首尾滚动验证.jpg)、[绿色勾近景](dist/previews/2026-11-22-title-scroll-r9/绿色勾-弹窗近景.png)、[补充交接](docs/handoff-title-scroll-r9-2026-11-22.md)。R8 视频为修正前历史预览。
- 当前修改在源码和本地预览中；APK 仍为 0.6.40，未重新打包、提交或推送，Android 真机未测。下一次打包须带上 R8 与 R9 全部修改。

---

# 当前进度：七项优化 R8（Codex，2026-11-22 18:43 东京时间）

- 已完成开局 3/4 人头像进度、后立直 BGM 连续替换、二响／三响全部赢家特效、原版大厅称号、称号解锁与回大厅提示、资料卡接缝／ID 修正、隐藏成就条。
- 原版有效称号 130 条／106 张原图，122 条（含无称号）开放，8 条保留玩法目标。原表 303 条相关任务支持内部计数；混合类免除非玩法要求。特殊规则和休闲普通场尚未开放，其对应目标继续锁定。旧存档已获称号保留。
- Node 215、Python 8、Unity 476 项通过；已录制本地验证场景，检查 16:9／20:9 和完整多响顺序。详见 [本轮交接](docs/handoff-seven-fixes-2026-11-22.md)、[连续预览](dist/previews/2026-11-22-seven-fixes-r8/七项优化-完整界面预览.mp4)。Android 真机未测。
- 本轮源代码和资源已修改，未提交／推送、未新建 APK 或发布；安装包仍为下方 0.6.40，尚不包含 R8。下一步按新打包指令同步全部本轮文件，再做签名、入包和手机验证。
- 隔离录制后暂存工程已恢复，原 CharacterPackService 的 Saber 覆盖保持原 SHA256。没有改用户玩家记录、角色／装扮公开下载目录、暂存区或分支；保留旧 APK 的既有删除状态。

---

# 当前开发进度／Codex 与 Claude Code 交接

- 更新时间：2026-11-22 00:30（东京时间）；上次执行：Codex（0.6.40 / 88 APK 与源码推送完成）。
- 共享 Git 根目录：`E:\MyWorkSpace_E\YunJianRiiChi`；Unity 工程：`unity/`；版本：6000.6.4f1。
- 当前分支：`main`；0.6.40 源码提交 `a674b84d729f4df5adde3a29d73985b4ff0a06ab` 已推送并核对 origin/main。本节记录源码提交，含最终交接更新的最新 HEAD 以 `git log -1` 为准。
- 0.6.33–0.6.40 源码、资源、测试与交接已按显式清单提交；保留旧 0.4.0／0.5.0 APK 的本机删除、未选历史产物和既有本机资源。源码提交后暂存区为空。
- 最新可安装包：**0.6.40 / 88**（2026-11-22 构建），包含玩家页 R4–R7 与原有 R40/R41；下一次出包用 **0.6.41 / 89**。
- 历史轮次：20:55 Codex 只完善了交接文档。21:56 Claude 轮按用户对成片的两条反馈做了 R41 修正（见下节），没有提交、推送、出包、发布或清理缓存。

## 0.6.40 / 88 构建与源码提交（Codex，2026-11-22）

- 用户已明确授权生成 APK、提交并推送 GitHub、更新交接。本机 [APK](dist/yunjian-riichi-unity-0.6.40.apk)，368,081,448 字节；SHA-256 `d988b49eeffc53248e59f6008506f7666056e4c3964e01712926018b2bb25cce`。
- v1/v2、独立 API-23 v1、原证书、ZIP 与 16 KB 对齐通过；Node 209、Python 8 通过。构建强制重新导入 20 张玩家页纹理，APK 内再次检查原尺寸、单级 mipmap、可读遮罩和原字体；核对 7728 个役满与 100 个 Profile 资源。
- ProjectSetup 固化称号／使用中／立绘框／页签／遮罩的导入规则，防止重新导入覆盖手工 meta。版本常量及主 ProjectSettings 均为 0.6.40 / 88。保留此前 Saber 兼容覆盖，以 `scripts/phone-test/CharacterPackService.patch` 记录，并提供分步等价的构建入口。
- [本轮交接](docs/handoff-unity-0.6.40.md)、[基础核验](dist/unity-0.6.40-verification.json)、[功能核验](dist/unity-0.6.40-feature-verification.json)、[玩家页入包核验](dist/unity-0.6.40-profile-verification.json)。原始日志在 build/release-0.6.40/。
- 源码提交 [`a674b84d`](https://github.com/Rtyu3221cc/YunJianRiiChi/commit/a674b84d729f4df5adde3a29d73985b4ff0a06ab) 已推送 main，并通过远端 ref 与 GitHub 文件读取核对。APK 不进 Git，未创建 GitHub Release；Android 真机未测。旧 APK 的本机删除和历史未选预览不加入本次提交。
- 暂存工程现为本版构建输入，保留 CharacterPackService 的原覆盖；后续仍在主工程修改。下一步在手机上覆盖安装，查玩家页触摸／滑动、段位终局、双手机同步和 R41 GPU 效果。

下方 R1–R7 为阶段历史；当前安装包与源码状态以上方 0.6.40 记录为准。

## 玩家信息页 R7：使用中比例与立绘边框（Codex，2026-11-21）

- 使用中原图 130×99 旧导入为 128×128，禁用 NPOT 重采样与 mipmap 后恢复原比例。立绘框恢复原始 120×120，保留原 50 像素九宫格；立绘底图恢复 304×650。既有 PNG 和 GUID 不变。
- 补回原版 UI_PlayerInfo 节点 16 的 waitingroom_mask 原素材及 36／37／37／34 边框，将非零 alpha 轮廓合并为缓存裁切区，修正矩形立绘透出边框底角的问题。只修改玩家页局部绘制，保留 CharacterFraming 和存档规则。
- [使用中放大对照](dist/previews/2026-11-21-player-info-r7/使用中标记-原版与修正对照.jpg)、[立绘底角修正](dist/previews/2026-11-21-player-info-r7/立绘底角-修正前后.jpg)、[完整边框对照](dist/previews/2026-11-21-player-info-r7/立绘边框-原版与修正对照.jpg)、[10 秒实录](dist/previews/2026-11-21-player-info-r7/玩家信息页-R7-比例与边框预览.mp4)。
- Unity 85 项、Node 209 项、Python 8 项通过；复看 16:9／20:9。视频 200 帧全部解码并核对方向。细节与已知预览日志异常见 [修正说明](docs/玩家信息页使用中比例与立绘边框修正-2026-11-21.md)，证据在 build/player-info-source-r7/review/。
- 主工程已更新；暂存工程恢复，CharacterPackService 原覆盖保留。下次构建同步玩家页源码、3 份纹理 meta、新遮罩及 meta、native-art.json，连同 R4–R6 修改一起出包。APK 仍为旧 0.6.39 R1；未构建、发布、测 Android 真机、提交或推送。

## 玩家信息页 R6：称号比例与字体／页签（Codex，2026-11-21）

- 修正 14 张称号被 TextureImporter 的 NPOT 重采样改成 256×64 的问题，恢复 338×65／66 原始尺寸，保留 PNG 和原 GUID。相同位置的首枚称号可见区域从 222×52 恢复为 288×52，宽度恢复、高度相同。
- 场别页签按原 75×75 素材的 20／35 边框绘制九宫格，禁用两个页签纹理的 NPOT 重采样。成就标题和场别标签直接使用原版 fengyucumaokai 40 号字，计数使用原版 haolong_0。标签按参考片保留「段位場／友人場／活動場」字形；场别数据键不变。
- [称号放大对照](dist/previews/2026-11-21-player-info-r6/称号比例-原版与修正对照.jpg)、[字体与页签修正前后](dist/previews/2026-11-21-player-info-r6/成就栏与页签-修正前后.jpg)、[原版对照](dist/previews/2026-11-21-player-info-r6/成就栏与页签-原版对照.jpg)、[16 秒专项预览](dist/previews/2026-11-21-player-info-r6/玩家信息页-R6-两处修正预览.mp4)。
- Unity 专项 76 项、Node 209 项、Python 8 项通过；复看 16:9／20:9，成片 320 帧全帧解码。原字体与两个页签素材的引用、尺寸、来源见 [修正说明](docs/玩家信息页称号比例与页签字体修正-2026-11-21.md)；运行证据位于 build/player-info-source-r6/review/。
- 主工程已更新，暂存工程恢复。下一次构建同步玩家页源码、16 份纹理 meta 和新增 Profile/Fonts 及 meta。APK 仍为旧 0.6.39 R1；未出包、未测 Android 真机、未提交或推送。成就计数仍为不可用占位。

## 玩家信息页 R5 逐组件精修（Codex，2026-11-21）

- 按原视频、UI_PlayerInfo / UI_TitleBook / UI_ChangeName 及布局组件逐项核对，输出 [17 组原版／R4／R5 局部对照](dist/previews/2026-11-21-player-info-r5/index.html)。修正文字尺寸和颜色、分区底纹、牌列比例与间隔、雷达／高光／走势位置、称号簿行位置和改名弹窗；保留原版隐藏节点状态。
- [原片与本轮视频](dist/previews/2026-11-21-player-info-r5/玩家信息页-原片与组件精修对照.mp4)、[完整交互视频](dist/previews/2026-11-21-player-info-r5/玩家信息页-R5.mp4)。走势使用原图圆点、高分猫图标及逐点展开；改名使用透明输入样式、原版占位提示和“我取好了”文字。
- Unity 100 项检查通过，含 16:9／20:9 的原版点击坐标、上下限、空昵称、弹窗拦截、空列表及滚动。Node 209、Python 8 项通过。两支视频全帧解码，核对 25 个走势点和 24 条连接。
- [逐组件核对说明](docs/玩家信息页逐组件核对-2026-11-21.md) 记录具体坐标、图片来源及数据边界。成就条使用不可用占位“—”；风格算法、称号解锁和本地免费改名规则不变。活动场仍兼容 competition 存档键。
- 主工程已更新；暂存工程录制后恢复，原有 CharacterPackService 覆盖保持。APK 仍为 0.6.39 R1，未出包、未测 Android 真机、未提交或推送。下次构建前同步玩家页源码、Profile/native-art.json 与新增 Native 原图及 meta。

## 玩家信息页 R4 源码核对（Codex，2026-11-21）

- 用户确认具备界面和素材复制使用授权。已核对本机 4.0.16 的 UI_PlayerInfo、UI_PlayerTitle、UI_TitleBook、UI_GetTitle，及主界面 792 节点的预制体。按原画布尺寸修正主面板，替换称号图片、高光徽章、立绘框、页签、字体和使用中标记。纠正 R3 将获得称号弹窗背景用于单个称号的错误。
- [原录像与本轮对照视频](dist/previews/2026-11-21-player-info-r4/玩家信息页-原片与源码修正对照.mp4)、[完整交互预览](dist/previews/2026-11-21-player-info-r4/玩家信息页-R4.mp4)、[关键画面对照](dist/previews/2026-11-21-player-info-r4/玩家信息页-原片对照.jpg)。对照按页面状态剪辑，保留各段原速；角色和演示数据不同。
- Unity 57 项检查通过，含原图加载、称号佩戴与卸下、原有本地 ID、昵称和终局记录，复看 16:9 和 20:9。成片全帧解码，检查 25 个走势点和 24 条连接。证据在 build/player-info-source-r4/review/。
- 共享规则中的 Node 回归 209 项、Python 角色输入回归 8 项通过。隔离预览日志中另有装扮校验目录和编辑器搜索索引异常，详见源码核对说明，未修改相关模块。
- 称号获得方式先采用保留现有离线解锁条件的方案。具体原版称号映射、源码证据、资源来源及剩余数据差异见 [源码核对说明](docs/玩家信息页源码核对与修正-2026-11-21.md)。原版成就系统与最近窗口的风格算法尚未接入，本轮修正显示层。
- 当前 APK 仍为 0.6.39 的 R1。下次出包要同步两份 C#、Profile/titles.json、新 Native 和 TitleIcons 资源及 meta，再按原流程构建。暂存工程在录制后恢复。

## 玩家信息页 R3（Codex，2026-11-21）

- 按《點擊進入玩家信息.mp4》重新校准分区和阅读顺序。三麻／四麻放回立绘旁，场别回到上方，精选和牌、风格／高光和走势依序纵排，使用项目的深蓝和暖金色。走势沿用 R2 的坐标修复，ID 保留独立区域。
- 称号移除自绘图标，使用已有提取目录中与工程内字节一致的 title_get_bg.png 和 title_spilit.png 作为共用底板、分隔线。称号名称、佩戴和解锁逻辑仍走本机档案。提取目录没有单个称号的徽章图。
- [R3 预览 MP4](dist/previews/2026-11-21-player-info-r3/玩家信息页-R3.mp4)（65.4 秒，17 章节）和 [R2／R3 对照](dist/previews/2026-11-21-player-info-r3/玩家信息页-修正前后.jpg)。使用隔离数据在 Unity 编辑器复验 16:9 和 20:9，41 项检查通过，核对成片的 25 个走势数据点和 24 条连接线。当前 0.6.39 APK 仍为 R1。
- 主工程改动在 unity/Assets/Scripts/LobbyController.PlayerInfo.cs。暂存工程已恢复至录制前状态，新一轮构建前同步该文件。

## 玩家信息页 R2（Codex，2026-11-21）

- 复看《點擊進入玩家信息.mp4》的主页、称号簿、改名和三麻／四麻切换关键帧。玩家信息页使用云间日麻自绘称号和高光图标，称号簿与主页共用徽章。段位、模式、精选牌型、风格、高光和走势分别布局，玩家 ID 移到立绘下方。
- 修正走势线段在缩放面板内的坐标变换，折线端点与数据点对齐。称号图标作为缓存纹理绘制，避免在滚动容器里错位。既有档案格式、称号解锁条件和段位算分沿用。 另核对已有的雀魂 4.0.16 段位与称号提取目录，称号部分有配置、路径索引和共用界面图，独立称号徽章不在这份提取中。
- [R2 预览 MP4](dist/previews/2026-11-21-player-info-r2/玩家信息页-R2.mp4)（65.4 秒，17 章节）和 [修正前后对照](dist/previews/2026-11-21-player-info-r2/玩家信息页-修正前后.jpg)。使用隔离数据在 Unity 编辑器录制，验过 16:9 和 20:9 的显示与关键操作、41 项检查、走势的 25 个数据点和 24 条连接线。现有 0.6.39 APK 为 R1，R2 尚未出包和真机测试。
- 主工程变化位于 unity/Assets/Scripts/LobbyController.PlayerInfo.cs。录制后的暂存工程已恢复，下一次出包要把该文件同步到暂存工程。

## 0.6.39 功能预览视频（Codex，2026-11-21）

- [玩家信息页与段位 MP4](dist/previews/2026-11-21-0.6.39-preview/0.6.39-玩家信息页与段位.mp4)（65.4 秒，17 个章节）。从大厅头像进入，依次演示空档案、四麻和三麻战绩与段位表、走势场次切换、友人场／比赛场、风格说明、佩戴称号和改昵称。00:54.6 起是四麻半庄终局示例，顺位分 +80、素点 +16，回到玩家信息后段位进度由 354 更新为 450 PT。
- [役满特效修正对照 MP4](dist/previews/2026-11-21-0.6.39-preview/0.6.39-役满特效修正对照.mp4)（30.5 秒，3 个章节）。左侧使用已有 R40 实录，右侧重新录制 0.6.39 的 R41，等速对照国士无双、纯正九莲宝灯和清老头的桌面飞牌与全屏演出，重点展示爆点、水波圈和划光时序。
- 两支均为暂存 Unity 工程录制的静音画面。玩家战绩与终局使用隔离的演示数据。录制过程的玩家档案和操作检查共 40 项通过，成片全帧解码并检查关键画面。日志、章节、校验报告及录制入口在 build/2026-11-21-0.6.39-preview/。本轮是编辑器预览，Android 真机仍待验证。

## 0.6.39 / 87 本机测试包（Claude，2026-11-15 08:36，最新）

- APK：[yunjian-riichi-unity-0.6.39-local.apk](dist/yunjian-riichi-unity-0.6.39-local.apk)，366,834,626 字节，SHA-256 `2c02a32dff991855e504dbe4728cdb1f46dfb3ecd0d9f06693702e641dccbc23`（`dist/SHA256-unity-0.6.39-local.txt`）。
- 构建流程：版本常量改为 0.6.39／87 并同步暂存工程；在暂存工程 `BuildAndroid` 构建，日志 `build/player-info-r1/apk/android-0.6.39.log`；然后用 `scripts/sign-unity-apk.ps1` 签名。
- 构建前用全量对比确认暂存工程与主工程一致。差异只有：换行符、两个编辑器专用文件夹 `.meta` 的 GUID、一份第三方说明文档，以及有意保留的 `CharacterPackService.cs` 覆盖（SHA-256 不变）。
- 核验（均通过）：
  - [基础核验](dist/unity-0.6.39-local-verification.json)：v1/v2、独立 v1、原证书 `d1d8e506…dc2f`、16 KB 对齐；aapt2 读出的清单版本为 0.6.39／87；宿主输入（含新 engine.js）与目录逐字节一致；音频与手型资源齐全。
  - [功能核验](dist/unity-0.6.39-feature-verification.json)：新脚本 `scripts/verify-feedback-apk-r41.py`，版本从 APK 清单读取。检查 7,728 个役满资源与当前 motion，6 个场景的划光颜色曲线，L0 framing，39 个 Profile 资源，段位／信息页等编译代码；确认编辑器测试代码未入包。旧的 `verify-feedback-apk-r39.py` 版本写死为 0.6.38，保留作历史，不要再用于新包。
- 预览：[玩家信息与段位预览](dist/previews/2026-11-15-player-info/index.html)。内容是参考录像帧与 Unity 实际渲染的对照（主页／三麻／无记录／称号簿／改昵称／两张段位表），外加终局页、大厅名牌、宽屏和 R41 役满修正图；由 `scripts/package-player-info-preview.py` 生成，附 `manifest.json`。
- 构建后清理 C 盘：删除两个旧构建留下的 Gradle transforms，释放 1.24 GB，保留最新一次的 transforms 和 `modules-2`。
- **Android 真机未测**。重点测：
  - 打一局段位场后，终局页显示段位变化，玩家信息页有记录；
  - 两台手机同房间时，对方的段位和称号显示正确；
  - 信息页触摸、称号簿滑动、改昵称输入法；
  - R41 的爆点、水波圈和划光时序；
  - 以往的待测项。
- 15 项役满对照视频仍是 R40 版本，没有重录。

## 玩家信息页与段位算分 R1（Claude，2026-11-14 22:44）

按用户参考视频（`E:\MyWorkSpace_E\video\1114\claude`）完成。详细规则、文件表与验证见 [玩家信息与段位](docs/玩家信息与段位-2026-11-14.md)。

- **规则**：
  - 段位表按视频录入；段位分 = 顺位分 + 素点；跌破 0 降一级，初心不降。
  - 顺位分为自定默认值（四麻半庄 +80/+40/0、东风 +40/+20/0，三麻半庄 +100/0、东风 +50/0，末位按表减分），在 `unity/Assets/Resources/Majsoul/Profile/rank-rules.json` 调整。
  - 只有段位场改变段位，四麻、三麻分开计算。
- **引擎**：终局给出 `standings`／`rules`，带每座位的整局统计；同分按离起家近者排前，供托归第一。玩家的段位和称号经 `profile` 同步给他人。两份 `engine.js` 一致。
- **客户端**：
  - 本机档案在 PlayerPrefs `riichi.player.v1`。
  - 终局时记录一次；终局页显示素点、本家 PT 变化和段位条。
  - 大厅头像打开新的玩家信息页，带称号簿、改昵称、段位说明表等弹窗。
  - 大厅名牌、房间卡、开场和 HUD 改为真实段位与称号。
  - 段位徽章复制自既有 APK 提取 `build/apk-rank-title-study/delivery`。
- **测试修复**：`tests/ai.test.cjs` 有一例没有恢复共享的 `RiichiAI.choose`，这就是 `--test-isolation=none` 下 `session-flow` 两项旧失败的原因，已修复。
- **验证**：
  - Node 两种模式均 209/209；Python 8/8。
  - `scripts/test-player-record.ps1`：25 项通过，13 张截图在 `build/player-info-r1/review2/`，已人工查看。
  - Android 真机未运行。
- **待用户确认**：顺位分默认值、8 个自定称号、改昵称是否加冷却。中途退出目前不记录这局，也没有惩罚。
- 已打入 0.6.39／87（见上节）。

## R41：飞牌爆点位置与划光时序（Claude，2026-11-14 21:56）

用户对照成片反馈：① 桌面飞牌特效位置不对（国士无双，爆点落在和牌张远侧）；② 牌列未出现时高光已出现（纯正九莲宝灯）。

1. **爆点位置**：`effect_baodian` 预制体根节点保留原编辑场景偏移 `(0.0243,-0.0015,0.1911)` 源单位（约 2.1 世界单位，朝牌桌远侧）；拖尾无此偏移所以原本正常。`unity/Assets/Scripts/YakumanCinematic.cs` 初始化爆点时改用 `normalizeSurfaceOrigin:true` 将根节点归位到和牌张。原 Lua `ShowYiManEffect` 源码本机未找到，此结论来自预制体数据与录像比对。
2. **划光时序**：`huaguang` 的原始片段除位移外还有 `material._Color` 动画（rgb 平时为 0，仅两次扫过各约 0.4 秒升到 1，alpha 恒为 1）。导入用的着色器只有 `_TintColor`，编辑器采样时该通道被丢弃，划光常亮。受影响 6 个场景：`fan_chunzhengjiulianbaodeng`、`fan_jiulianbaodeng`、`fan_qinglaotou`、`fan_qinglaotou18`、`fan_ziyise`、`fan_ziyise18`；其余 15 个含 `huaguang` 的场景用旧着色器，导入正常。新增 `scripts/repair-yakuman-highlight-r41.py`，从保留的原始片段解码并补一条 `_TintColor` 曲线（幂等）；每份 motion 仅新增 1 条曲线，其余逐项不变。修改前副本在 `build/yakuman-alignment-r41/before/`。`scripts/import-yakuman-r39.py` 与 `NativeEffectR11Import.cs` 未改，**重新导入后需再跑一次该修复脚本**。
3. **桌面水波圈（22:05 追加）**：`effect_baodian` 里的 `quan01`（0–1.2 秒每 0.2 秒一圈）、`quan`（1.2 秒一圈）和 `guang`（光晕）都是水平公告板，粒子本来就在发射，但挂点用的是牌桌牌的枢轴（贴着桌布，y≈0），整片被桌布深度遮住。APK 牌模型以中心为枢轴，现在 `YakumanCinematic.TileCenter` 按和牌张网格包围盒中心挂爆点（国士无双实测 y 0→0.12）。实录中 0.33–1.8 秒可见扩散圈和光晕，与原片时段一致。颜色按源数据（暖橙→黄绿）；原片在蓝色桌布上偏青，本机桌布不同，未改颜色。拖尾仍挂在原枢轴，未动。`tests/YakumanFilmCapture.cs` 另加爆点粒子状态日志（`*-burst.txt`）。
4. 为不覆盖 R40 证据，`scripts/capture-yakuman-video-r40.ps1` 新增 `-Output`，`tests/YakumanFilmCapture.cs` 读取 `YUNJIAN_FILM_OUTPUT`；不传时行为不变。

验证（本轮实际执行）：

| 验证 | 结果 | 证据 |
| --- | --- | --- |
| Unity 编辑器实录 3 项（国士无双、清老头、纯正九莲宝灯） | 已查看关键帧：爆点闪光与星点在和牌张处；牌列出现前无划光，扫光两次落在牌面上 | `build/yakuman-alignment-r41/capture/`，及同目录三张 JPG |
| 水波圈修正后实录 2 项（国士无双、纯正九莲宝灯） | 已查看国士无双前导关键帧，扩散圈与光晕可见；无编译错误 | `build/yakuman-alignment-r41/ripple/`、`国士无双-桌面水波圈.jpg` |
| Node 默认隔离 | 202/202 通过（水波圈修改前运行；之后只改 C#，未重跑） | `build/yakuman-alignment-r41/node-default.log` |
| Node `--test-isolation=none` | 当时 200 通过、2 失败（`session-flow` 旧问题；22:44 已查明并修复，见上节） | `build/yakuman-alignment-r41/node-no-isolation.log` |
| Python 角色输入 | 8/8 通过 | 本轮命令输出 |
| 未运行 | `scripts/test-yakuman-r39.ps1` 23 场景检查；九莲宝灯、字一色及两份 18 张变体的实录；15 项对照成片重新合成；Android 真机 | 只做了数据审计和 3 项实录 |

- 交付目录的对照 MP4、`index.html`、`verification.json` **仍是 R40 版本**，不含本轮修正；需要新成片时重录全部 15 项后再对齐、合成。
- 录制脚本在 Windows PowerShell 5.1 下 `ConvertFrom-Json` 解析 `packs-windows.json` 失败，需用 Codex 运行时的 `pwsh.exe`（`%USERPROFILE%\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\`），并把 Codex 的 `rg.exe` 目录加入 PATH。
- 主／暂存工程的 `YakumanCinematic.cs` 与全部 motion 逐字节一致；暂存 Saber 覆盖摘要不变。
- 下一步：等用户看效果；确认后可重录 15 项并合成新对照，或按下文流程出 0.6.39／87。

## R40 任务与已完成结果（Codex）

用户对 0.6.38 截图反馈部分牌面偏暗、牌列码放／位置与原片不同，要求逐项核对并交付原版对照视频，明确必须包含牌飞上去的过程。参考为 `../video/1114/codex/役滿特效.mp4` 和本地雀魂 4.0.16 APK。

1. 修正演出原生坐标与牌桌转换坐标的光方向差异，仅在演出牌材质上设置局部光方向，保留源明暗层次；并按当前牌桌的牌面／牌背装扮绑定。
2. 牌列只将网格牌计为手牌槽，保留同层爆点粒子的源动画开关。四暗刻原控制器含一个未启用的四杠子状态，旧匯入同时播放两段导致姿态覆盖；现按默认状态修正四暗刻和两份 18 张变体，23 场景共 180 条生效轨道，原始片段输入保留。
3. 桌面前导按 `DesktopMgr.ShowYiManEffect`：0.15 秒延迟 → 抖动／翻起 → 向上加速及拖尾 → 2.15 秒进入全屏 → 完整播放 8 秒。克隆牌飞起时隐藏接触阴影，退出后恢复原牌可见状态。
4. 补 15 组明确的 L0 立绘布局；其余 471 个皮肤使用正确的一姬基准和既有裁切，修正飞牌开场立绘落到屏幕外。其余场景 JSON 数据逐项不变，保持原 LF 换行。
5. 已交付 15 种役满的并排视频，均包含桌面飞起、天空飞牌、结算手牌展开及收尾；已查看成片关键帧和全部牌列。右侧使用一姬，手牌按原片重建后经 `WinDetail` 动态绑定，开发清单不会替换实战手牌。

本轮技术细节、完整文件清单和可复制复验步骤见 [役满牌面与飞牌对照](docs/役满牌面与飞牌对照-2026-11-14.md)。

## 交付物与对应版本

| 内容 | 当前入口／文件 | 状态 |
| --- | --- | --- |
| 15 项役满对照及段落跳转 | [index.html](dist/previews/2026-11-14-yakuman-comparison/index.html) | 本轮修正后的实际 Unity 编辑器录制 |
| 完整对照视频 | [含完整飞牌 MP4](dist/previews/2026-11-14-yakuman-comparison/役满原版与修正对照-含完整飞牌.mp4) | 1920×640、30 fps、4,575 帧、152.5 秒、85,314,710 字节 |
| 视频核验与段落信息 | [verification.json](dist/previews/2026-11-14-yakuman-comparison/verification.json) | 全片解码及关键帧检查；SHA-256 `cc97c57a697733aab5bc54c32f0fce5b3f7c31624a70743aae79bfcd87032431` |
| 上一版测试包 | [0.6.38 本机 APK](dist/yunjian-riichi-unity-0.6.38-local.apk) | 364,877,168 字节；不含 R40 起的修正，最新包见顶部 0.6.39 |
| APK 报告 | [基础核验](dist/unity-0.6.38-local-verification.json)、[画面资源核验](dist/unity-0.6.38-visual-verification.json) | 0.6.38 原有签名和包内容核验 |
| 全手型图集 | [260 张浏览入口](dist/previews/2026-11-14-all-hands/index.html)、[ZIP](dist/previews/2026-11-14-all-hands.zip) | 21 套专属手型及普通／旧手型的实际渲染 |
| 立直／开局立绘对照 | [预览入口](dist/previews/2026-11-14-effects-and-portraits/index.html) | 0.6.38 的虚影祝祷和立绘清晰度修正 |

APK SHA-256：`1eb4fda5e279afc8e0e1e102729a4d27d08e23c040f4c68e4a185f97fe391871`。视频和 APK 摘要在本次文档交接中重新读取文件核对。

对照视频为**静音画面对照**，不能证明音效通过。两侧均为 16:9、同速，只调整起点；原片片段超出区间处标明定格。原片角色、牌桌、压缩及粒子随机不同，未宣称逐像素一致；Android 真机仍未验证。

## 验证结果与已知问题

以下是上轮实际执行的结果，本次仅重新核对其磁盘报告，未重新运行测试。

| 验证 | 结果 | 证据 |
| --- | --- | --- |
| Unity 役满编辑器检查 | 23 场景，1,433 项通过；包含向上飞牌、2.15 秒切换和结算恢复 | `build/yakuman-alignment-r40/final-review/report.json` |
| Node 默认隔离模式 | 202/202 通过 | `build/yakuman-alignment-r40/node-default.log` |
| Node `--test-isolation=none` | 当时 200 通过、2 失败（`session-flow`；原因已在 22:44 查明为 `ai.test.cjs` 未恢复共享 AI，已修复） | `build/yakuman-alignment-r40/node-no-isolation.log` |
| Python 角色输入 | 8/8 通过 | 上轮 `python -m unittest discover -s tests -p test_character_inputs.py` 的实际输出 |
| 对照视频 | 全部 4,575 帧解码、尺寸／时间戳及关键帧通过 | 交付目录的 `verification.json` 和 `成片飞牌与四暗刻核验.jpg` |
| Android 真机 | 未运行 | 编辑器录像和包验证不能代替真机验证 |

- R39 旧 `build/feedback-1114-r39/yakuman-review/report.json` 在调试时被旧脚本清理逻辑移除，现以 R40 最终报告复验。旧截图、0.6.38 APK 及 APK 报告保留；测试脚本已改为只清理实际指定输出目录。不要再引用不存在的旧报告。
- 其余角色手部材质尚未逐套完成亚丝娜级别的 MatCap／PBR 适配；赤麟不在当前角色目录，旧猫爪资源不在可装备列表，图集已有说明。
- 本项目仍为立直麻将；角色每套 133 条语音中 110 条已接入已有事件，其余 23 条缺少对应玩法／养成事件，保留试听，没有新增四川麻将玩法。
- 旧轮次的冷启动、资源准备、多响、拔北、流局、左右家喊话背景等真机待测项继续保留，详见下方历史归档，不代表已取消或已验证。

## Claude 接手顺序

1. 先读取 `AGENTS.md`、`CLAUDE.md`、本页和本轮详细说明，运行共享规则中的 Git 只读检查；从当前共享根目录继续，不切到 `.publish`。当前任务已完成编辑器和视频交付，先结合用户对成片的新反馈决定开发范围。
2. 优先打开视频目录逐项查看，特别是国士无双／小四喜的牌面、四暗刻斜向牌列、桌面飞起到天空的连续过程。需要改动时先检查 `unity/Assets/Scripts/YakumanCinematic.cs` 和三份修正 motion；完整路径见详细说明。
3. 代码或资源变化后使用详细说明中的复验命令，输出到新的 review 子目录，保留现有最终报告与视频；区分自动测试、编辑器预览和真机测试。
4. 若用户要求新 APK，先把 `ProjectSetup.cs` 改为 0.6.40／88，同步暂存工程后构建、签名，再用 `scripts/verify-character-audio-apk.py` 与 `scripts/verify-feedback-apk-r41.py` 核验（命令见顶部 0.6.39 一节）。
5. 完成后更新本页和详细说明。提交、推送、切分支、发布资源、修改公开 URL／摘要、Release 均按 `AGENTS.md` 的授权规则执行；本轮没有这些操作。

## 暂存工程与下次构建

- 编辑器：`D:\Unity\Lib\6000.6.4f1\Editor\Unity.exe`；缓存工程：`build/phone-test-r24/stage/unity`。本次核对 `YakumanCinematic.cs`、`Characters/framing.json` 和三份修正 motion 在主／暂存工程中逐字节一致。
- **保留暂存工程 `CharacterPackService.cs` 的 LocalSaberPart 临时覆盖，不能整文件覆盖。** 当前 SHA-256 为 `3fb23e2ad7253463cfb8eb408c46a2b3882494aee250d184d1435ab77641f6d3`，本次再次核对不变。新素材、运行代码、资源和 `.meta` 要按修改清单同步，不执行覆盖整个工程的同步。
- 当前 `unity/Assets/Editor/ProjectSetup.cs` 和暂存工程均为 0.6.39／87；主 `ProjectSettings.asset` 仍记旧 0.6.22／70。以 `ProjectSetup` 常量和实际 APK 为准，不能只看旧 YAML；`ProjectSetup.BuildAndroid()` 会先调用 `Configure()` 设置包名、显示名和版本。
- 构建入口：`YunJian.Riichi.Editor.ProjectSetup.BuildAndroid`；签名入口：`scripts/sign-unity-apk.ps1`。核验用 `scripts/verify-character-audio-apk.py <apk> <报告>`（签名、对齐、清单版本、宿主输入、音频、手型），以及 `scripts/verify-feedback-apk-r41.py <apk> <报告>`（版本从清单读取，检查役满、Profile、段位代码，并确认编辑器测试代码未入包）。旧的 `verify-feedback-apk-r39.py` 版本写死为 0.6.38，不再使用。新功能如需核验，应在 r41 脚本上追加检查。
- Python 可使用 Codex 运行时自带解释器（详细说明有命令），旧历史中「没有系统 Python」不代表当前无法运行脚本。Unity／Node 受限环境若出现 IPC 或 `spawn EPERM`，应区分环境失败与代码失败。
- 出包后沿用既有缓存清理约定：只处理核验过的旧 Gradle transforms，保留 `modules-2`；不要直接运行含 D 盘旧固定删除路径的 `clear-project-generated-cache.ps1`。0.6.39 出包后已按此清理（释放 1.24 GB）。

## 前几批成果与历史入口

| 批次 | 已实现内容 | 详细说明 |
| --- | --- | --- |
| 0.6.33／81 | 补 50 份特效音频；角色已有语音触发 | [音效核对](docs/特效音效核对-2026-11-11.md)、[语音触发](docs/角色语音触发适配-2026-11-13.md) |
| 0.6.34／82 | 修正神火坠霄等真实装扮预览无声和循环生命周期 | [预览音效修正](docs/预览音效修正-2026-11-14.md) |
| 0.6.35／83 | 大厅／宿舍语音字幕及清理生命周期 | [字幕说明](docs/角色语音字幕-2026-11-14.md) |
| 0.6.36／84、0.6.37／85 | 角色专属默认手型、亚丝娜材质补全 | [手型与材质](docs/角色专属默认手型-2026-11-14.md) |
| 0.6.38／86 | 虚影祝祷黑牌、开局立绘清晰度、原生役满演出和全手型图集 | [1114 反馈修复](docs/1114反馈修复与役满演出-2026-11-14.md) |
| 0.6.39／87 | R40 役满牌面光照与飞牌、R41 爆点／水波圈／划光，以及玩家信息页与段位 | [役满对照](docs/役满牌面与飞牌对照-2026-11-14.md)、[玩家信息与段位](docs/玩家信息与段位-2026-11-14.md) |

整理前的完整进度页逐字节保存在 [历史归档](docs/DEVELOPMENT-history-2026-11-14.md)，包含旧版 APK、旧轮次待测清单和完整协作记录。归档中的「最新」「下一版」均是当时状态，以本页当前版本为准。[旧协同手册](docs/CODEX-HANDOFF.md) 保留 2026-11-06 基线，不能替代当前交接。
