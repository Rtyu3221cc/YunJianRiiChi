# 云间日麻动态皮肤进场 R1

2026-12-04 15:45 东京时间。Codex 完成主工作区实现和命令行检查。Claude 接手后在暂存工程导入、构建附件和运行预览。公开目录和既有角色包保持原样。

## 行为

- 启动遮罩完全退场后，在第一帧可见大厅主页启动出战皮肤的 Spine `greeting`。先清空旧轨道并恢复 setup pose，再从 0 秒无混合播放，结束后接 `idle`。大厅登录语音继续由原有 `CharacterVoicePlayback.Home` 播放。
- 启动预载最多 8 秒。主页亮相后若选中皮肤的骨骼或已安装附件仍在加载，再给 3 秒，期间可用该皮肤静态图。静态皮肤和关闭动态立绘时走原绘制路径。离开大厅或更换皮肤会停用当前进场实例。
- 角色下载任务按字节合计本体和可选附件。两个文件分别续传、校验并写收据。本体成功后可直接选用，附件失败可从资源列表续传。删除角色同时清理同目录附件、收据和部分文件。
- 每次启动异步检查已安装角色的附件。启动时不存在或摘要无效的附件走后台补齐，成功后下一次启动进大厅启用同步演出。当前大厅保持原来的播放时序。失败下次启动重试。
- R1 只在大厅主页渲染 EffectRoot，并只从 greeting 事件发音。四套附件的构建输入均保留 click、celebrate 的原始音效和现有状态数据，留给后续界面接入。

## 原始数据

| 角色与皮肤 | EffectRoot 节点 | 粒子系统 | 网格渲染器 | Animator |
| --- | ---: | ---: | ---: | --- |
| 芙莉莲 `fulilian` 40012803 | 105 | 60 | 12 | 4 状态 |
| 菲伦 `feilun` 40012903 | 156 | 91 | 31 | 4 状态 |
| 休塔尔克 `xiutaerke` 40013003 | 16 | 5 | 0 | 源 prefab 无 Animator |
| 尤贝尔 `youbeier` 40013103 | 176 | 99 | 38 | 4 状态 |

- 从 R10 缓存导出四套 EffectRoot 的层级、Transform、激活状态、网格及子网格、材质、纹理和粒子序列化模块。菲伦的 19 个子发射器指针按原 prefab 节点重新绑定。原版 Lua 依动画名切换 EffectRoot 分支，常驻 `sustain` 留在活动集合。休塔尔克按该分支机制启动 greeting 粒子。
- 12 个原动画状态使用 Unity 序列化流里的曲线区段、密集帧和常量回填原属性名。包括 GameObject 激活、Transform、材质 UV／透明度和粒子 `simulationSpeed`。尤贝尔 greeting 100 条绑定、1.983333 秒，随 Spine 的 4.700 秒窗口播放，较短的原 Animator clip 结束后持有末帧。尤贝尔 click 源文件时长 1 秒且曲线为空，导入用未挂接的时长标记。菲伦 greeting、idle、click 各有 6 条材质曲线指向相同两个失效路径，EffectRoot 和 ExportRoot 均无目标。这 18 条留在导出 JSON 的 `unbound` 中供审计。
- ExportRoot 的世界空间 Canvas 下，EffectRoot 与各 Spine 层共用原点。以尤贝尔为例，EffectRoot 平移约 `(-77.29, 561.97)`，缩放 `2.85696`。原 SkeletonGraphic 采用默认 Canvas `referencePixelsPerUnit=100`，乘 SkeletonDataAsset `0.01` 后得到原 Spine 单位到源 Canvas 单位约 1:1。运行时用当前 IMGUI 立绘的逻辑边界和等比适配反推相机投影，两个层一起跟随 flip、A0 构图及 `LobbyIllustrationSettings`。 [Spine 4.2 SkeletonGraphic 源码](https://github.com/EsotericSoftware/spine-runtimes/blob/4.2/spine-unity/Assets/Spine/Runtime/spine-unity/Components/SkeletonGraphic.cs)
- `GlobalMask` 是 alpha 为零的 Unity UI RawImage。原 `SpineMaskRenderMgr` 从它读取遮罩贴图、世界中心及尺寸，在大厅主相机的边界内供两个 shader 采样。尤贝尔中心 `(-500, 1284)`，原图区域 `1432 × 1076`、缩放 `6.31`，芙莉莲也有独立遮罩。R1 按源坐标对两者做相同的区外全裁和区内 alpha 相乘。Spine 的三角揭幕仍由骨骼自己的 ClippingAttachment 计算。原 Lua 明确给友人房使用单独的 cameraMini 流程并关闭该全局遮罩。房间及其他位置沿用本项目当前绘制路径。
- 材质来源均为 `FizzFX/Standard`。导入沿用 R10 `YunJian/NovR10EffectParticle` 的属性及纹理适配，由它生成 `YunJian/SkinEntranceParticle`，补入源 GlobalMask、次纹理采样及离屏 alpha 混合。保留原队列，四套 EffectRoot 材质队列均在 Spine 的 3000 之后。效果用单独的禁用相机手动渲染，普通和加色像素以 PMA 合成，加色像素不依赖覆盖 alpha。预览需核对星点、边缘光线、白闪与遮罩的实际 GPU 结果。
- 原 `SpineEffect` 用 Spine 事件所在动画查 Lua `character/skin` 表，`AudioMgr` 从 `audio/skin/` 加载并走音效音量。骨骼和配置路径不同的情况已查明。菲伦的骨骼 AudioPath 空，原表用 `fl_se_40012903`。休塔尔克骨骼 `x_se_40013003` 返回 404，原表实际用 `xtek_se_40013003`。已从这四个原表目录取得 greeting、click、celebrate，共 12 个 MP3。 [原 CDN 资源清单](https://game.maj-soul.com/assetbundles/DXT/bundle_info_so.majset)

来源记录见 [provenance.json](reference/skin-entrance/provenance.json)。`sha256` 是原 bundle 摘要，`objectSha256` 是容器对象序列化内容摘要。独立 MP3 的 `sha256` 是文件摘要，`bundle` 和 `pathID` 为空。未随源码交付原 bundle 或解出的 Lua 文件。动画流和材质属性编码的实现参考对应解析工具的格式说明。 [AssetStudio 动画流](https://github.com/Perfare/AssetStudio/blob/master/AssetStudio/Classes/AnimationClip.cs)、[AssetRipper 材质属性绑定](https://github.com/AssetRipper/AssetRipper/blob/master/Source/AssetRipper.Processing/AnimationClips/CustomCurveResolver.cs)

## Claude 导入及构建

先把下方修改清单中的 Unity 文件同步到 `build/phone-test-r24/stage/unity`，保留资源和脚本的 `.meta`。合并 `CharacterPackService.cs` 时保留暂存版 `LocalSaberPart` 及 `Asset`／`DisplayAsset` 的两处调用。覆盖补丁位于 `scripts/phone-test/CharacterPackService.patch`。本轮核对的原暂存文件 SHA-256 是 `d9932fd079cbc77c07b14308956b6d3fa34484f7b0b9adddbc28086e9e97454e0`。

```powershell
$entranceRepo = 'E:\MyWorkSpace_E\YunJianRiiChi'
$entranceUnity = 'D:\Unity\Lib\6000.6.4f1\Editor\Unity.exe'
$entrancePython = 'C:\Users\Rtyu3221\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe'
$env:YUNJIAN_SKIN_ENTRANCE_REPO = $entranceRepo
$entranceStage = Join-Path $entranceRepo 'build/phone-test-r24/stage/unity'
$entranceBuild = Join-Path $entranceRepo 'build/skin-entrance'
Set-Location -LiteralPath $entranceRepo

& $entrancePython -I scripts/export-skin-entrance.py --fetch-audio
if ($LASTEXITCODE -ne 0) { throw 'EffectRoot export failed' }

function Invoke-SkinEntranceUnity($entry, $target, $log, [switch]$Play) {
    $unityArguments = @('-batchmode', '-projectPath', ('"' + $entranceStage + '"'),
        '-buildTarget', $target, '-executeMethod', "YunJian.Riichi.Editor.$entry",
        '-logFile', ('"' + (Join-Path $entranceBuild $log) + '"'))
    if (!$Play) { $unityArguments += '-quit' }
    $process = Start-Process -FilePath $entranceUnity -ArgumentList $unityArguments -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne 0) { throw "$entry failed. See $log" }
}

Invoke-SkinEntranceUnity 'SkinEntranceBuild.Import' 'StandaloneWindows64' 'import.log'
Invoke-SkinEntranceUnity 'SkinEntranceBuild.BuildWindows' 'StandaloneWindows64' 'build-windows.log'
Invoke-SkinEntranceUnity 'SkinEntranceBuild.BuildAndroid' 'Android' 'build-android.log'

& $entrancePython -I scripts/character-packs.py finalize --kind entrance --build-root build/skin-entrance
if ($LASTEXITCODE -ne 0) { throw 'Entrance catalog finalize failed' }
node scripts/sync-character-registry.cjs --check --entrance-dir build/skin-entrance/candidate
```

- Python 输入是 `build/rank-stick-r10/native-export/bundles/` 和 `build/skin-entrance/verified-event-audio/`。已校验音效存在时 `--fetch-audio` 使用本地文件，缺失时按 provenance 固定地址和摘要恢复。导出到 `build/skin-entrance/source/`。
- Unity 入口把资产写入所运行工程的 `Assets/CharacterPacks/Source/<key>/Entrance/<skin>/`，共用 shader 位于 `Assets/CharacterPacks/Source/EntranceRendering/`。首次生成的 Unity 资产及其 `.meta` 应成对保留，重复导入复用已有资产。
- 两个平台的附件分别写入 `build/skin-entrance/windows/` 和 `android/`。每个附件自带依赖。已存在角色本体构建的源目录扫描排除 `Entrance/`。
- `attachment-plan.json` 已写入预定地址。完整候选 `packs-*.json` 在两个平台实际 bundle 生成后写入 `build/skin-entrance/candidate/`。本轮候选 URL 对应尚未发布的 `character-entrance-2026-12`。

## 编辑器预览

将 `tests/SkinEntranceReview.cs` 复制进暂存工程的 `Assets/Editor/`。预览入口必须启用图形，且由入口自行退出 Play，沿用上面的 PowerShell 函数执行以下命令。

```powershell
$env:YUNJIAN_SKIN_ENTRANCE_PACKS = $entranceBuild
foreach ($entranceSize in @('1600x900','1600x720')) {
    $env:YUNJIAN_SKIN_ENTRANCE_SIZE = $entranceSize
    $env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $entranceRepo "dist/previews/2026-12-04-skin-entrance/r1-$entranceSize"
    Invoke-SkinEntranceUnity 'SkinEntranceReview.Run' 'StandaloneWindows64' "review-$entranceSize.log" -Play
}
```

每次运行用真实 R10 Windows 尤贝尔角色包装入新隔离目录，并用实测文件尺寸及摘要注入 Windows 进场附件记录。报告检查首个大厅可见帧、0 秒 Spine track、事件音效、特效像素、idle、后台缺包／同尺寸损坏／传输失败／下一次启动重试、静态皮肤、关闭动态立绘，以及手动下载和删除。截图覆盖 0～3 秒每 0.2 秒及 4.70／4.90 秒，输出 `report.json` 和失败时的 `failed.txt`。请按两种比例与 `reference/` 表格逐时刻对看，重点检查三角顶点与星光相对位置。

## 发布流程

在用户批准资源发布后，用同一 `--kind entrance --build-root build/skin-entrance` 分别执行 `stage` 与 `publish`。使用 `verify` 读取 GitHub 附件的大小和 digest。公开确认后，用 `merge-entrance` 合入两份客户端目录，再执行 `node scripts/sync-character-registry.cjs --check`。该命令读取 `published.json`，只合入本批角色的 `entrance` 字段。角色皮肤目录和引擎白名单继续沿用现有条目。

## 已验证与待核对

| 已运行命令或检查 | 结果 |
| --- | --- |
| `node --test --test-isolation=none tests/*.test.cjs` | 252 通过 |
| `& $entrancePython -I -m unittest discover -s tests -p test_character_inputs.py` | 14 通过 |
| `& $entrancePython -I scripts/export-skin-entrance.py --fetch-audio` | 4 皮肤、453 节点、255 粒子、81 网格渲染器、12 状态及 12 条音效 |
| `& $entrancePython -I build/skin-entrance-check-csharp.py` | Unity 6000.6.4f1 Roslyn，Runtime 141 个源文件和 Editor 84 个源文件均退出 0 |
| `finalize --kind entrance --build-root build/skin-entrance/catalog-contract-smoke` 与候选 `--check` | 8 份元数据测试样本通过，样本只用于目录验证 |
| `git -c core.whitespace=cr-at-eol diff --check` | 通过。直接使用默认参数会报工作区已有的 CRLF 与行末空白 |
| 当前 DXT 清单与旧皮肤根 prefab | 旧 19 套均确认缓存可解析且对应当前清单。报告在 `build/skin-entrance/older-root-check.json` |

命令日志在 `build/skin-entrance/`。Unity 导入、Shader 编译、Windows／Android 实际附件构建、Play Mode 截图和 Android 真机均待 Claude 运行，本轮沙箱未启动 Unity。也未运行 GitHub stage／publish／merge，未构建 APK。旧 19 套待下载及核对依赖包、旧材质变体、事件音效和构图，再做逐套预览。

## 文件清单

| 位置 | 修改 |
| --- | --- |
| `unity/Assets/Scripts/` | `CharacterIllustration.cs`、`CharacterPackService.cs`、`CharacterPackService.Entrance.cs`、`SkinEntranceAsset.cs`、`SkinEntranceVisual.cs`、`LobbyController.SkinEntrance.cs`、`LobbyController.cs`、`LobbyController.Preload.cs`、`LobbyController.Dorm.cs`、`CharacterResourceUi.cs`、`ResourceDownloadUi.cs` |
| `unity/Assets/Editor/` | `SkinEntranceBuild.cs`、`NativeEffectR11Import.cs`、`CharacterAssetImport.cs`、`BuildCharacterPacks.cs`、`BuildNovemberCharacters.cs` |
| `unity/Assets/Resources/Majsoul/Characters/` | `CharacterSpine.shader` |
| `scripts/` | `export-skin-entrance.py`、`skin-entrance-curves.py`、`character-packs.py`、`sync-character-registry.cjs` |
| `tests/` | `SkinEntranceReview.cs`、`skin-entrance.test.cjs` |
| `docs/` | 本交接和 `reference/skin-entrance/provenance.json` |

五个新增 Unity C# 资产各有固定 `.meta`。原共享进度文件保留原有字节。本轮只写主工作区文件与 `build/` 下本地验证产物。

## R2 · 2026-12-04 东京时间

### 白闪与播放路径

- 主工程和暂存工程的 `m_ActiveColorSpace=0` 都是 Gamma。没有读取到原客户端的 PlayerSettings。尤贝尔的 `lizi02`、`x/01–03` 和数个亮光材质是 `SrcAlpha, One`，`lizi01/03` 则是 `SrcAlpha, OneMinusSrcAlpha`。发光材质 `youbeier_1_053/054` 的 `_MainAlpha` 分别为 5 和 2。它们用 `FizzFX/Standard` 的 `_MainColor`、`_MainAlpha` 和遮罩，`_TintColor` 属于另一个 shader 分支。
- 两处可从代码和原 GLES 变体确认的亮度差异。R1 在乘全局遮罩之后钳制 alpha，原 shader 先钳制再乘全局遮罩，原始 alpha 大于 1 时，R1 的半透明遮罩段可产生额外能量。另一个是 R1 在 ARGB32 中把叠加的 RGB 逐次钳位，最终将已饱和的加色项叠到大厅底图和角色白色区域。逐式检查表明加色项在离屏合成时保留目标 alpha，PMA 合成只加一次离屏 RGB。
- R2 还原遮罩顺序和 Standard 次贴图默认值，保留原 blend、发射参数及队列。进场临时 RT 优先使用 ARGBHalf，低端回退 ARGB32。尤贝尔在二次合成前压缩高亮溢出，低亮度流光和普通覆盖项保留原强度。曲线阈值 0.12、压缩强度 3.5 为根据 R1 对照选定的初始值，需用 R2 密集帧确定峰值是否匹配。
- R1 在特效父层额外乘 SkeletonDataAsset 的 0.01 并用同倍率缩小投影。Hierarchy 粒子抵消这两次变换，Local 和 Shape 粒子不会完整继承父层倍率，尤贝尔 greeting 的 `x/ci` 是 Local。R2 让相机直接使用原 Canvas 坐标，保留 EffectRoot 约 2.857 的实际根缩放，按节点深度覆盖旧 `cameraMini` 的裁剪范围。发光各节点对画面峰值的定量归因仍需 Unity 逐帧读回。 [Unity 分通道混合](https://docs.unity3d.com/Manual/SL-Blend.html)
- Lobby Lua 在首次大厅亮相直接进入 `greeting`。`greeting_init` 在角色获得和皮肤预览路径特殊处理。R2 大厅仍从 `greeting` 开始。逐套预览额外检查三层的 400506、带 `greeting_init` 的 402904 及内置一姬 400107。部分 EffectRoot 只有 celebrate 或 sustain 分支，这些附件仍保留原节点并在大厅按实际 greeting／idle 分支表现。

### 重试与日志

- 产品按角色跟踪进场 Bundle 的打开与读资产请求。在对 `.part` 做 Unity 兼容性校验前，关闭同角色的旧 Bundle 并等待未完成请求收尾，替换期间拦住再次打开。校验要求每个目录地址都能加载正确类型的 `SkinEntranceAsset`。先替换文件，最后原子写入收据。摘要错误或缺收据的旧文件被清理，本体仍可用。
- R1 日志中的 `DirectoryNotFoundException` 来自 `WardrobePackService.ValidateInstalled`，测试的预览模式把空目录里的装扮模拟为已安装。R2 测试启用真实装扮可用性，产品校验跳过纯素材预览，收据清除容忍目录消失。日志中的另一处 `MissingReferenceException` 出自 `SkinEntranceVisual.Dispose`，场景已先销毁根节点或相机。清理现在检查 Unity 对象是否仍存活。
- `SkinEntranceReview.Run` 在同一进程握住旧 Bundle 后触发重试，再测模拟进程重启。重启先退出旧场景、清静态缓存并调用 `AssetBundle.UnloadAllAssetBundles(true)`，随后重新装入测试场景。密集截图命名 `dense-1.200.png` 至 `dense-1.700.png`，含两端共 31 张。沿用原来 0.2 秒间隔的大厅截图序列。

### 资源和文件

- 由 `scripts/skin-entrance-cdn.py` 核验固定 DXT 清单，按真实容器路径选择皮肤依赖，包含 `common3d` 和 shader。解析序列化外部 CAB 引用及 FBX preload 表。11 个 CDN 文件的尺寸与清单 `fileSize` 不同，下载件均核对 UnityFS 头部长度，记录实收字节数和 SHA-256，已知资源再对照固定摘要。
- `scripts/export-skin-entrance.py`、`scripts/skin-entrance-curves.py` 导出 28 套 EffectRoot，含 5 个内嵌根、4,027 个节点、1,601 个粒子、83 个 Animator 状态及里央的 5 个 SkinnedMeshRenderer。原始 CDN bundle 全在 `build/`。下载与引用记录见 [provenance.json](reference/skin-entrance/provenance.json)。
- 原 `SpineEffect` 在收到事件时用当前轨道动画名，经 `AudioMgr` 查询 `character/skin` 的 `audio_greeting`。用原 `ExcelTool.PackGet` 的 Dmap 索引解出路径，保留原大小写。51 条 greeting 和 R1 已有 8 条 click／celebrate 全部取得 MP3 和摘要。清单原计 50 项，菲伦的动画事件存在而骨骼 AudioPath 为空，从原表补出第 51 项。休塔尔克原表是 `xtek_se_40013003/greeting.mp3`，相原舞 400506 与里央 40011202 亦从原表取得完整路径。未解决音频路径为 0。
- `SkinEntranceBuild.cs` 用 Unity 6 的完整 TextureImporter、AudioImporter 和 ShaderImporter 字段初始化 meta，兼容已有 R1 GUID，保留实测 RectTransform 判定。音效专用附件仅含入口 ScriptableObject 与 AudioClip。候选按角色生成 41 个可下载附件／平台，一姬 400107 从 `Resources/Majsoul/SkinEntrance/400107/Entrance` 读取，二阶堂美树在本批没有进场资源条目。
- 运行时代码在 `SkinEntranceAsset.cs`、`SkinEntranceVisual.cs`、`LobbyController.SkinEntrance.cs`、`CharacterPackService.Entrance.cs`、`WardrobePackService.cs`、`CharacterIllustration.cs` 和 `Resources/Majsoul/SkinEntranceComposite.shader`。测试和审核入口在 `tests/SkinEntranceReview.cs`，覆盖及分组断言在 `tests/skin-entrance.test.cjs`。

### Claude 复现顺序

把上节列出的 R2 Unity 文件及新 shader 的 `.meta` 同步到 `build/phone-test-r24/stage/unity`，把 `tests/SkinEntranceReview.cs` 放进该工程的 `Assets/Editor`。R2 未改主工作区 `CharacterPackService.cs`。实际比较确认暂存版相对于主工作区有 `LocalSaberPart` 及两处调用，核对时的暂存文件 SHA-256 为 `6ce7cc0b33848503f62e66c857f7343fd9c31869e87d12c6867445c31fd5cdff`。审核入口在 `CharacterRoster.PreviewOnly` 下读 `Assets/CharacterPacks/Source/`。暂存工程缺素材时，把对应角色的 `Skins/`、`Spine/` 和原 `.meta` 一起同步。额外样本还需要 `huiyeji`，内置一姬从现有 Characters Resources 读取。

```powershell
$entranceRepo = 'E:\MyWorkSpace_E\YunJianRiiChi'
$entranceUnity = 'D:\Unity\Lib\6000.6.4f1\Editor\Unity.exe'
$entrancePython = 'C:\Users\Rtyu3221\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe'
$entranceStage = Join-Path $entranceRepo 'build/phone-test-r24/stage/unity'
$entranceBuild = Join-Path $entranceRepo 'build/skin-entrance'
$env:YUNJIAN_SKIN_ENTRANCE_REPO = $entranceRepo
$env:YUNJIAN_SKIN_ENTRANCE_PACKS = $entranceBuild
Set-Location -LiteralPath $entranceRepo

& $entrancePython -I scripts/export-skin-entrance.py --fetch
if ($LASTEXITCODE -ne 0) { throw 'R2 export failed' }

function Invoke-R2EntranceUnity($entry, $target, $log, [switch]$Play) {
    $argsForUnity = @('-batchmode', '-projectPath', ('"' + $entranceStage + '"'),
        '-buildTarget', $target, '-executeMethod', "YunJian.Riichi.Editor.$entry",
        '-logFile', ('"' + (Join-Path $entranceBuild $log) + '"'))
    if (!$Play) { $argsForUnity += '-quit' }
    $process = Start-Process -FilePath $entranceUnity -ArgumentList $argsForUnity -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne 0) { throw "$entry failed. See $log" }
}

Invoke-R2EntranceUnity 'SkinEntranceBuild.Import' 'StandaloneWindows64' 'r2-import.log'
Invoke-R2EntranceUnity 'SkinEntranceBuild.BuildWindows' 'StandaloneWindows64' 'r2-build-windows.log'
Invoke-R2EntranceUnity 'SkinEntranceBuild.BuildAndroid' 'Android' 'r2-build-android.log'
& $entrancePython -I scripts/character-packs.py finalize --kind entrance --build-root build/skin-entrance
if ($LASTEXITCODE -ne 0) { throw 'R2 attachment finalize failed' }
node scripts/sync-character-registry.cjs --check --entrance-dir build/skin-entrance/candidate
if ($LASTEXITCODE -ne 0) { throw 'R2 candidate catalog validation failed' }

foreach ($entranceSize in @('1600x900','1600x720')) {
    $env:YUNJIAN_SKIN_ENTRANCE_SIZE = $entranceSize
    $env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $entranceRepo "dist/previews/2026-12-04-skin-entrance/r2-$entranceSize"
    Invoke-R2EntranceUnity 'SkinEntranceReview.Run' 'StandaloneWindows64' "r2-review-$entranceSize.log" -Play
}
$env:YUNJIAN_SKIN_ENTRANCE_SIZE = '1600x900'
$env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $entranceRepo 'dist/previews/2026-12-04-skin-entrance/r2-effects'
Invoke-R2EntranceUnity 'SkinEntranceReview.RunAllEffects' 'StandaloneWindows64' 'r2-review-effects.log' -Play
```

逐套入口输出 `<皮肤ID>.png`、`<皮肤ID>.json` 和汇总 `report.json`。拼图含 +0.0／0.3／0.6／0.9／1.2／1.5／2.0 秒以及 idle。JSON 含 Shader 错误、显式引用的缺贴图、节点数、粒子系统数、运行粒子数和渲染器数。两种大厅预览先对照尤贝尔 +1.200～1.700 秒与参考 2.20～2.70 秒，观察闪光中心和角色轮廓，再看各皮肤的持续粒子、网格、遮罩与构图。

### 验证与待核对

| 项目 | 当前结果 |
| --- | --- |
| `node --test --test-isolation=none tests/*.test.cjs` | 253 通过 |
| `python -I -m unittest discover -s tests -p test_character_inputs.py` | 14 通过 |
| `python -I build/skin-entrance-check-csharp.py` | Runtime 141 个源文件、Editor 84 个源文件，均退出 0 |
| `python -I scripts/export-skin-entrance.py --fetch` | 73 套目录覆盖，28 套 EffectRoot，59 个已核验音频，208 个已核验 CDN bundle |
| `node scripts/sync-character-registry.cjs --check` | 127 角色、500 套皮肤通过 |
| R2 Unity 导入、Shader GPU 编译、两平台附件构建、finalize 与候选检查 | 待 Claude 运行 |
| R2 大厅逐帧／重试／逐套截图、Android 真机 | 待运行 |

原数据有 153 条材质曲线在导出子树找不到绑定路径，集中于爱丽莎 403206 的 celebrate 2 条、Archer 40011103 四个状态 133 条、菲伦 40012903 三个状态 18 条。各曲线的原路径哈希和属性保留在 `build/skin-entrance/source/*/*/Animations/` 内的 `unbound`，供对照片时定位。部分旧 EffectRoot 还带碰撞器或未接入的 MonoBehaviour，R2 保留渲染及动画数据，逐套审核应关注这些皮肤的动态效果是否有差异。公开角色目录、既有发布附件与版本未变。本轮无 APK、Git 暂存、提交、推送或发布。

### 73 套动态皮肤覆盖表

| 皮肤 ID | 角色 key | EffectRoot | 已校验 greeting MP3 | 交付位置 |
| --- | --- | --- | --- | --- |
| 400107 | `yiji` | — | `YJ_SE_400107/greeting.mp3` | `Resources/Majsoul/SkinEntrance/400107` |
| 400305 | `jianai` | — | `TTJN_SE_400305/greeting.mp3` | `jianai-entrance-v1-{platform}.bundle` |
| 400306 | `jianai` | — | `TTJN_SE_400306/greeting.mp3` | `jianai-entrance-v1-{platform}.bundle` |
| 400406 | `qianzhi` | — | — | Spine |
| 400505 | `xiangyuanwu` | — | — | Spine |
| 400506 | `xiangyuanwu` | 独立 prefab | `xyw_se_400506/greeting.mp3` | `xiangyuanwu-entrance-v1-{platform}.bundle` |
| 400508 | `xiangyuanwu` | 独立 prefab | `XYW_SE_400508/greeting.mp3` | `xiangyuanwu-entrance-v1-{platform}.bundle` |
| 400706 | `bamuwei` | — | — | Spine |
| 400709 | `bamuwei` | — | `BMW_SE_400709/greeting.mp3` | `bamuwei-entrance-v1-{platform}.bundle` |
| 400905 | `zeniya` | — | — | Spine |
| 400907 | `zeniya` | — | `ZNY_SE_400907/greeting.mp3` | `zeniya-entrance-v1-{platform}.bundle` |
| 400908 | `zeniya` | 独立 prefab | `zny_se_400908/greeting.mp3` | `zeniya-entrance-v1-{platform}.bundle` |
| 401004 | `kawei` | — | — | Spine |
| 401105 | `sigongxiasheng` | — | — | Spine |
| 401305 | `yizhilaikong` | — | — | Spine |
| 401709 | `erzhigonghua` | — | `ezgh_SE_401709/greeting.mp3` | `erzhigonghua-entrance-v1-{platform}.bundle` |
| 401906 | `xiaoniaoyouchutian` | — | `XNYCT_SE_401906/greeting.mp3` | `xiaoniaoyouchutian-entrance-v1-{platform}.bundle` |
| 401907 | `xiaoniaoyouchutian` | — | `XNYCT_SE_401907/greeting.mp3` | `xiaoniaoyouchutian-entrance-v1-{platform}.bundle` |
| 402005 | `wushilanyangcai` | — | — | Spine |
| 402104 | `lianggongxingshu` | — | — | Spine |
| 402106 | `lianggongxingshu` | — | `LGXS_SE_402106/greeting.mp3` | `lianggongxingshu-entrance-v1-{platform}.bundle` |
| 402406 | `beijianshahezi` | — | `BJSHZ_SE_402406/greeting.mp3` | `beijianshahezi-entrance-v1-{platform}.bundle` |
| 402407 | `beijianshahezi` | — | `BJSHZ_SE_402407/greeting.mp3` | `beijianshahezi-entrance-v1-{platform}.bundle` |
| 402606 | `chutao` | — | `CT_SE_402606/greeting.mp3` | `chutao-entrance-v1-{platform}.bundle` |
| 402704 | `yuejianshan` | — | — | Spine |
| 402904 | `huiyeji` | — | — | Spine |
| 402907 | `huiyeji` | — | `HYJ_SE_402907/greeting.mp3` | `huiyeji-entrance-v1-{platform}.bundle` |
| 403004 | `ruyuelian` | — | — | Spine |
| 403204 | `ailisha` | — | — | Spine |
| 403206 | `ailisha` | 独立 prefab | `ALS_SE_403206/greeting.mp3` | `ailisha-entrance-v1-{platform}.bundle` |
| 403304 | `siqiqiansuili` | — | `SQQSL_SE_403304/greeting.mp3` | `siqiqiansuili-entrance-v1-{platform}.bundle` |
| 403805 | `fuji` | 内嵌 ExportRoot | `FUJI_SE_403805/greeting.mp3` | `fuji-entrance-v1-{platform}.bundle` |
| 403807 | `fuji` | 内嵌 ExportRoot | `fj_se_403807/greeting.mp3` | `fuji-entrance-v1-{platform}.bundle` |
| 404503 | `a37` | — | — | Spine |
| 404505 | `a37` | 内嵌 ExportRoot | `A37_SE_404505/greeting.mp3` | `a37-entrance-v1-{platform}.bundle` |
| 404603 | `jichuanxiang` | — | — | Spine |
| 404704 | `laien` | — | — | Spine |
| 404803 | `senchuanlingzi` | — | — | Spine |
| 404805 | `senchuanlingzi` | 独立 prefab | `LZ_SE_404805/greeting.mp3` | `senchuanlingzi-entrance-v1-{platform}.bundle` |
| 404806 | `senchuanlingzi` | — | `SCLZ_SE_404806/greeting.mp3` | `senchuanlingzi-entrance-v1-{platform}.bundle` |
| 405202 | `xiyuansiyiyu` | — | — | Spine |
| 405905 | `you` | 独立 prefab | `Y_SE_405905/greeting.mp3` | `you-entrance-v1-{platform}.bundle` |
| 405906 | `you` | — | `Y_SE_405906/greeting.mp3` | `you-entrance-v1-{platform}.bundle` |
| 406004 | `zekesi` | — | `ZKS_SE_406004/greeting.mp3` | `zekesi-entrance-v1-{platform}.bundle` |
| 406102 | `beiyuanlili` | — | — | Spine |
| 406703 | `qingluan` | — | — | Spine |
| 406704 | `qingluan` | 独立 prefab | `QL_SE_406704/greeting.mp3` | `qingluan-entrance-v1-{platform}.bundle` |
| 406803 | `ruyuecaiyin` | — | — | Spine |
| 406804 | `ruyuecaiyin` | — | `RYCY_SE_406804/greeting.mp3` | `ruyuecaiyin-entrance-v1-{platform}.bundle` |
| 407404 | `lanxing` | 独立 prefab | `LX_SE_407404/greeting.mp3` | `lanxing-entrance-v1-{platform}.bundle` |
| 407602 | `dongchengxuanyin` | — | — | Spine |
| 408304 | `yifu` | 内嵌 ExportRoot | `yf_se_408304/greeting.mp3` | `yifu-entrance-v1-{platform}.bundle` |
| 408404 | `linlang` | — | `LL_SE_408404/greeting.mp3` | `linlang-entrance-v1-{platform}.bundle` |
| 409003 | `jiushi` | — | `JS_SE_409003/greeting.mp3` | `jiushi-entrance-v1-{platform}.bundle` |
| 409203 | `ju` | — | `j_se_409203/greeting.mp3` | `ju-entrance-v1-{platform}.bundle` |
| 409502 | `nanfenghua` | — | `NFH_SE_409502/greeting.mp3` | `nanfenghua-entrance-v1-{platform}.bundle` |
| 409803 | `huayuqing` | — | `HYQ_SE_409803/greeting.mp3` | `huayuqing-entrance-v1-{platform}.bundle` |
| 409903 | `huayubai` | 内嵌 ExportRoot | `HYB_SE_409903/greeting.mp3` | `huayubai-entrance-v1-{platform}.bundle` |
| 40010703 | `yuanxiao` | 独立 prefab | `YX_SE_40010703/greeting.mp3` | `yuanxiao-entrance-v1-{platform}.bundle` |
| 40010803 | `jiantongying` | 独立 prefab | `JTY_SE_40010803/greeting.mp3` | `jiantongying-entrance-v1-{platform}.bundle` |
| 40010903 | `yuanbanlin` | 独立 prefab | `YBL_SE_40010903/greeting.mp3` | `yuanbanlin-entrance-v1-{platform}.bundle` |
| 40011003 | `saber` | 独立 prefab | `Saber_SE_40011003/greeting.mp3` | `saber-entrance-v1-{platform}.bundle` |
| 40011103 | `archer` | 独立 prefab | `Archer_SE_40011103/greeting.mp3` | `archer-entrance-v1-{platform}.bundle` |
| 40011202 | `liyang` | 独立 prefab | `LY_SE_40011202/greeting.mp3` | `liyang-entrance-v1-{platform}.bundle` |
| 40011203 | `liyang` | 独立 prefab | `LY_SE_40011203/greeting.mp3` | `liyang-entrance-v1-{platform}.bundle` |
| 40012203 | `tongren` | 独立 prefab | `tr_se_40012203/greeting.mp3` | `tongren-entrance-v1-{platform}.bundle` |
| 40012303 | `yasina` | 独立 prefab | `ysn_se_40012303/greeting.mp3` | `yasina-entrance-v1-{platform}.bundle` |
| 40012403 | `lifa` | 独立 prefab | `lf_se_40012403/greeting.mp3` | `lifa-entrance-v1-{platform}.bundle` |
| 40012503 | `shinai` | 独立 prefab | `sn_se_40012503/greeting.mp3` | `shinai-entrance-v1-{platform}.bundle` |
| 40012803 | `fulilian` | 独立 prefab | `fll_se_40012803/greeting.mp3` | `fulilian-entrance-v1-{platform}.bundle` |
| 40012903 | `feilun` | 独立 prefab | `fl_se_40012903/greeting.mp3` | `feilun-entrance-v1-{platform}.bundle` |
| 40013003 | `xiutaerke` | 独立 prefab | `xtek_se_40013003/greeting.mp3` | `xiutaerke-entrance-v1-{platform}.bundle` |
| 40013103 | `youbeier` | 独立 prefab | `ybe_se_40013103/greeting.mp3` | `youbeier-entrance-v1-{platform}.bundle` |

## R3 · 2026-12-04 东京时间

### R2 已验证的基线

Claude 在暂存工程导入了 51 套资源，分别构建 Windows 和 Android 各 41 个附件，finalize 和候选目录 `--check` 通过。尤贝尔大厅预览 1600×900、1600×720 各 87/87，包括同进程重试和模拟重启。两种分辨率的角色轮廓在白闪中可见，约 67 ms 的提前量按反馈保留。逐套审核的 28 套均生成拼图，报告没有 shader 错误或缺贴图。 [R2 预览与报告](../dist/previews/2026-12-04-skin-entrance/)

### 遮挡原因和排序依据

- R2 先合成全部 Spine，再把 EffectRoot 整张覆盖到前面。亚丝娜 40012303 的 `eff_1/sustain/d01` 是队列 2950，海面及邻近节点占用 2950–2965。莉法 40012403 的 `eff_1/sustain/1` 是 2955，海面及邻近节点占用 2955–2999。原版两套的主体 Spine 都在 3050。对照两张 `Skins/<id>/full.png` 及 R2 拼图，圆形水面应衬在角色和前景道具背后。
- 28 套 ExportRoot 都是世界空间 Canvas（RenderMode 2、overrideSorting 开、SortingLayerID 0、初始 SortingOrder 0）。检查的 54 个 `character.prefab` 没有独立 Canvas。原 `SpineEffect.GetSceneInfo` 载入 ExportRoot，按原始层数挂入 `/1`、`/2`、`/3`，单层从 `/2` 载入。原 `UI_Character_Skin` 将大厅目标排序号同时赋给 ExportRoot Canvas 和新加在 EffectRoot 上的 SortingGroup。原 `SpineMaskRenderMgr` 绑定主相机遮罩参数，未见它更改层或队列。Lua 源文件地址、PathID 和摘要可查来源表。 [原始资源来源](reference/skin-entrance/provenance.json) · [Unity Sorting Groups](https://docs.unity3d.com/Manual/class-SortingGroup.html)
- 分层阈值来自每个 `SkeletonGraphic.m_Material` 的显式队列或它的 shader `Queue` 标签。共享材质 `CatfoodSpineGraphic`、`Middle`、`Front` 的有效队列分别为 3000、3050、3100，Maskable 变体沿用对应队列。所有特效 Renderer 的 SortingLayerID 均为 0。R3 保留各 Renderer 的本地 SortingOrder 交给 Unity 在段内处理，按材质队列在 Spine 层之间分段。相同队列的 Spine 按原 Lua 挂载顺序，特效放在同队列 Spine 后面。后一个取法保留了尤贝尔 R2 已审过的 3050 光束，原数据未给出 Canvas 与 SortingGroup 在同值时的独立顺序。备用 Additive／Multiply／Screen 材质队列已记录，层内沿用 Spine 槽和混合次序。
- 400508 原包有两层，本项目目录的 `/main` 骨骼包含原 `/1` 的背景条目和 `/2` 的主体条目。R3 沿用该合并骨骼，以 `/2` 的 3050 为边界。其 38 个特效 Renderer 都在两条原始边界之后。其他皮肤以目录实际 `parts` 映射，其中 19 套使用独立的多层，400506 保留三层。40012103 和 40010704 无本批 EffectRoot 条目。
- 相机继续使用 R2 的 Canvas 坐标和遮罩，粒子及 Animator 每帧只取样一次。每个有活动 Renderer 的段各自使用原 PMA 路径。菲伦 `eff_2/celebrate/02x/trail2/c04` 的两个材质分别为 3040 和 3100，两个段只绘制各自材质槽。全在最前一段的尤贝尔沿用 R2 单次特效合成和高亮压缩。
- R2 对子发射器的 `SerializedObject` 清表能消除 Claude 遇到的幽灵条目。根因是原子发射器指针通过 Editor JSON 变成 `instanceID: 0` 后，原数组条目仍进入了 Unity 模块。R3 在导出阶段将组件 JSON 的数组清空，只在 `effect.json` 保留独立的节点、类型、属性和概率绑定。导入从空模块调用 `AddSubEmitter`，旧输入会明确报需重新导出。

### Claude 复现

从 R2 已通过的暂存工程起步，同步 `unity/Assets/Editor/SkinEntranceBuild.cs`、`unity/Assets/Scripts/SkinEntranceAsset.cs`、`SkinEntranceVisual.cs`、`CharacterIllustration.cs`、`LobbyController.SkinEntrance.cs`、`LobbyController.Dorm.cs` 的本轮差异。将 `tests/SkinEntranceReview.cs` 放回暂存工程的 `Assets/Editor/`。Saber 的 `LocalSaberPart` 暂存覆盖仍是 R2 已记录的摘要。沿用 R2 环境变量和 `Invoke-R2EntranceUnity` 函数，从仓库根目录运行下列命令。

```powershell
& $entrancePython -I scripts/export-skin-entrance.py --fetch
if ($LASTEXITCODE -ne 0) { throw 'R3 export failed' }
Invoke-R2EntranceUnity 'SkinEntranceBuild.Import' 'StandaloneWindows64' 'r3-import.log'
Invoke-R2EntranceUnity 'SkinEntranceBuild.BuildWindows' 'StandaloneWindows64' 'r3-build-windows.log'
Invoke-R2EntranceUnity 'SkinEntranceBuild.BuildAndroid' 'Android' 'r3-build-android.log'
& $entrancePython -I scripts/character-packs.py finalize --kind entrance --build-root build/skin-entrance
if ($LASTEXITCODE -ne 0) { throw 'R3 attachment finalize failed' }
node scripts/sync-character-registry.cjs --check --entrance-dir build/skin-entrance/candidate
if ($LASTEXITCODE -ne 0) { throw 'R3 candidate catalog validation failed' }

$env:YUNJIAN_SKIN_ENTRANCE_SIZE = '1600x900'
$env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $entranceRepo 'dist/previews/2026-12-04-skin-entrance/r3-effects'
Invoke-R2EntranceUnity 'SkinEntranceReview.RunAllEffects' 'StandaloneWindows64' 'r3-review-effects.log' -Play

foreach ($entranceSize in @('1600x900','1600x720')) {
    $env:YUNJIAN_SKIN_ENTRANCE_SIZE = $entranceSize
    $env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $entranceRepo "dist/previews/2026-12-04-skin-entrance/r3-$entranceSize"
    Invoke-R2EntranceUnity 'SkinEntranceReview.Run' 'StandaloneWindows64' "r3-review-$entranceSize.log" -Play
}
```

审核入口在同一 idle 取样新增 `<id>-spine.png`，跳过 EffectRoot，保留同一个 Spine 画幅及原全局遮罩。每套 JSON 增加有效 Spine 层、各段所处位置、Renderer 数及跨段材质 Renderer 数。先对照 40012303、40012403 的同帧拼图、仅 Spine 截图和静态立绘，再核对 19 套独立多层皮肤及尤贝尔的两种分辨率密集帧。

### R3 命令行验证

| 已运行项目 | 结果 |
| --- | --- |
| `node --test --test-isolation=none tests/*.test.cjs` | 255 通过 |
| `python -I -m unittest discover -s tests -p test_character_inputs.py` | 14 通过 |
| `python -I build/skin-entrance-check-csharp.py` | Runtime 141 份源文件、Editor 84 份源文件，均退出 0 |
| `python -I scripts/export-skin-entrance.py --fetch` | 28 套排序证据，2,750 个原始 Renderer，59 条已核验音效 |
| 导出结构核对 | 1,601 个粒子组件的旧子发射器数组均为空，独立的 30 条绑定都指向有效粒子节点。Saber 本身没有有效子发射器绑定。 |
| R3 Unity、R3 两个平台附件、finalize、画面对照及 Android 真机 | 待 Claude 运行 |

### 逐套分段证据

下表每个段写作「原始队列范围 × Renderer 数」。队列范围只取该段实际分配的材质槽。菲伦 40012903 的混合材质 Renderer 在两段各计一次。各套 Canvas、SkeletonGraphic 材质及 PathID 和每个 Renderer 的层级路径、队列、本地排序值、分段归属见完整记录。 [28 套排序明细](reference/skin-entrance/render-order.json)

| 皮肤 | Spine 层与有效队列 | Spine 之前 | /1 之后 | /2 之后 | /3 之后 |
| --- | --- | --- | --- | --- | --- |
| 400506 | /1 3000, /2 3050, /3 3100 | — | 3002–3040 × 24 | 3051 × 1 | — |
| 400508 | /2 3050 | — | — | 3050–3060 × 38 | — |
| 400908 | /1 3000, /2 3050 | 2952–2955 × 4 | — | 3060–3099 × 80 | — |
| 403206 | /2 3000 | 2999 × 27 | — | 3001–3051 × 12 | — |
| 403805 | /2 3000 | 2990 × 5 | — | 3001 × 20 | — |
| 403807 | /2 3000 | — | — | 3100–3180 × 135 | — |
| 404505 | /1 3000, /2 3050 | — | 3020–3038 × 9 | — | — |
| 404805 | /1 3000, /2 3050 | — | 3000–3020 × 20 | 3050–3060 × 4 | — |
| 405905 | /2 3050 | 3000–3014 × 23 | — | 3051–3055 × 4 | — |
| 406704 | /2 3000 | — | — | 3002–3195 × 2 | — |
| 407404 | /1 3050, /2 3050 | 3010–3021 × 25 | — | 3050–3081 × 88 | — |
| 408304 | /1 3000, /2 3050, /3 3100 | — | 3000–3030 × 132 | — | — |
| 409903 | /2 3000 | — | — | 3050–3080 × 60 | — |
| 40010703 | /1 3000, /2 3050 | — | 3001–3030 × 56 | 3121–5000 × 27 | — |
| 40010803 | /1 3000, /2 3050, /3 3100 | — | 3000–3040 × 28 | 3055–3070 × 10 | 3150–3175 × 79 |
| 40010903 | /1 3000, /2 3050 | — | 3005–3032 × 30 | 3051–3150 × 105 | — |
| 40011003 | /1 3000, /2 3050 | — | 3000–3048 × 72 | 3050–3300 × 290 | — |
| 40011103 | /1 3000, /2 3050 | — | 3001–3048 × 129 | 3051–3200 × 151 | — |
| 40011202 | /1 3000, /2 3050 | — | 3001–3030 × 23 | 3051–3201 × 30 | — |
| 40011203 | /1 3000, /2 3050, /3 3100 | — | 3002–3018 × 37 | 3051–3080 × 78 | — |
| 40012203 | /1 3000, /2 3050, /3 3100 | — | 3000–3049 × 54 | 3051–3099 × 61 | 3100–3200 × 47 |
| 40012303 | /1 3000, /2 3050 | 2950–2965 × 20 | 3000–3030 × 52 | 3050–3121 × 89 | — |
| 40012403 | /2 3050 | 2955–2999 × 48 | — | 3060–3965 × 72 | — |
| 40012503 | /1 3000, /2 3050, /3 3100 | — | 3000–3015 × 105 | — | 3100–3101 × 8 |
| 40012803 | /1 3000, /2 3050 | — | 3001–3040 × 33 | 3051–3075 × 39 | — |
| 40012903 | /1 3000, /2 3050 | — | 3005–3048 × 61 | 3052–3120 × 62 | — |
| 40013003 | /1 3000, /2 3050 | — | 3040 × 5 | — | — |
| 40013103 | /2 3050 | — | — | 3050–3102 × 137 | — |

## 发布与合入 · 2026-12-04 17:40 东京时间（Claude）

- 用户明确批准「Publish and merge」。`character-packs.py stage --kind entrance` 先上传到草稿并逐个核对 82 个附件的大小与摘要，`publish` 公开为预发布 [character-entrance-2026-12](https://github.com/Rtyu3221cc/YunJianRiiChi/releases/tag/character-entrance-2026-12)（未设 latest），`verify` 通过。日志：`build/skin-entrance/github-stage.log`、`github-publish.log`、`github-verify.log`。
- `merge-entrance` 合入两份 `CharacterDirectory/packs-*.json`：各 41 条 `entrance`，127 个角色记录除新增字段外与 HEAD 逐项相同。`sync-character-registry --check`、Node 255、Python 14 重新通过；暂存工程目录已同步。
- Claude 预览期间对 `SkinEntranceBuild.cs` 的三处修正（RectTransform 判定、纹理 2D 形状、子发射器清空）已由 R2/R3 吸收或保留；Unity 生成的进场素材已镜像回主工程 `unity/Assets/CharacterPacks/Source/*/Entrance/`、`EntranceRendering/` 和 `Resources/Majsoul/SkinEntrance/400107/`。
- 仍未出 APK、未做 Android 真机验证，源码未提交或推送。

## APK 0.6.50 · 2026-12-05 16:36 东京时间（Claude）

- 用户批准后出本地手机测试包 0.6.50 / 98：`powershell -File scripts/build-skin-entrance-0650.ps1`。在 0.6.49 流程上多同步 `Font`、`SkinEntrance` 目录、`SkinEntranceComposite.shader`、`Characters/CharacterSpine.shader` 及进场相关编辑器脚本；暂存工程 `CharacterPackService.cs` 改为校验「主文件 + Saber 覆盖行」而不是固定摘要。
- 产物 `dist/yunjian-riichi-unity-0.6.50.apk`，378958605 字节，SHA256 `3e7a78fcf9850732656da2fd8acb9b72b2a6902122f41806bd8a1c5b814427ef`。构建日志 `build/release-0.6.50/android-0.6.50.log`（Result: Success，无 shader／编译错误）。
- `scripts/verify-skin-entrance-apk.py` 20 项：进场运行时代码在包内、编辑器构建／审核代码不在；包内两份目录与源文件逐字节一致，各 127 个角色、41 个指向 `character-entrance-2026-12` 的附件；合成 shader、一姬 Entrance 资产与 greeting 音频、资源名字体入包；`CharacterSpine`（常驻 shader，位于 globalgamemanagers.assets）带大厅画布遮罩属性；14 个相关源码与暂存工程一致。其余 11 份旧检查全部通过。
- Android 真机未测。

## R4 · 终局 celebrate

2026-12-05 20:31 东京时间。主工程接入终局首位角色和庆祝，候选附件计划与审核入口已就绪。

### 原版与本轮行为

| 本地依据 | 核对结果 |
| --- | --- |
| `build/skin-entrance/cdn/lua-text/ui_gameend.lua` 第 1 行，搜索 `player_datas[i[1].seat]`、`1.3+0.8*#i`、`self.character:SetSkin(l)` | 首位的 `full` 在实战、牌谱和观战均载入。实战且 `charid~=0` 才触发 celebrate 和首位语音。`celebrate_delay=1` 先 idle，延迟后对未加载的角色调用 `ChangeDefaultAnim`，对已加载的角色调用 `DoAnim`。三麻 3.7 秒、四麻 4.5 秒。 |
| 同文件 `Btn_Next` 的 `a.LevelChange` 和 `_closeRankList` | 原版延用同一个 `self.character` 控件。关闭卡片后淡出，并在 0.3 秒回调把它切为自家皮肤。R4 按本轮任务指定的结果，在段位页继续显示首位角色并延续同一时间轴。 |
| `ui_gameend.lua` 的 `illust_container/illust/illust`，`ui_gameend_builder.lua` 的 `container_players`；`scripts/import-final-settlement-resources.py` 指向的 APK prefab | 本地 APK prefab 的 `root` 子节点绘制顺序为 `blackmask`、`illust_container`、`container_players`、标题、奖励页。角色与特效铺在卡片和按钮后面。IMGUI 同顺序绘制，Spine 与 EffectRoot 都以 B2 立绘作为投影锚点并捕获全画布。20:9 沿用结算画布的等比适配。 |
| `tools.lua` 第 1 行，搜索 `IsSkinCelebrateDelay`、`Spine_SetAnimation`、`Spine_AddAnimation`；`skin.lua` 的 `Dmap` | 已有表项仅 `celebrate_delay=1` 延迟，原版缺表项也走延迟。本项目 73 套均有表项。用 `PackGet` 对应列解析音频，保留原路径的大小写。 |
| `spineeffect.lua` 的 `SpineEffect:DoAnim`、`PlayAnimator`、`AnimationState.Start/End/Event` | 各层依次用非循环 `celebrate` 和循环 `celebrate_idle`。原版 EffectRoot 对应 `Play(...,-1,0)`，只有嵌套 Animator 传入 `HasState` 检查开关。R4 也检查本地合成 controller 的实际状态，缺状态时保留现有状态并按分支启停。`celebrate_idle` 保持 celebrate 分支和原根状态。事件按当前动画名查表，从 `audio/skin/` 播放并使用音效音量。 |
| 同文件 `CelebrateAnimPreprocess` | `SpecialCelebratePreprocess_ChiMuMao2606` 只为 405004 替换冠军最佳和牌的牌网格。405004 不在本项目的角色、皮肤或附件目录内，此分支未接入。 |

- 实战三麻和四麻使用终局 `standings` 所确定的第一席，旧结果仍走现有 `Rank` 的积分与起家顺序。观战显示相同首位角色及其默认姿势，无庆祝或首位语音。未知或本机未下载的角色，经 `CharacterRoster.Skin` / `CharacterFraming` 回退到一姬。AI 有已安装的已选皮肤时显示该形象，走默认姿势。关闭动态立绘或静态皮肤时显示静图。预期附件缺失或验证失败时使用 idle，有效 v1 即使缺庆祝音效仍可播画面。音效和语音分别遵守各自音量。
- 首位语音由结算时间轴触发一次。先按四麻 50,000／三麻 70,000 判断 `game_top_big`，若该语音未随角色安装则继续按末局荣和检查 `game_top_ron`，最后落到 `game_top`。静态皮肤与关闭动态立绘仍保留实战语音。
- 尤贝尔偏移 JSON 列 `celebrate=4733`、`celebrate_idle=4000` 毫秒。角色包源 `Spine/40013103/2/skeleton.bytes` 与本地 DXT `youbeier_1.skel.txt` SHA-256 同为 `584d20f97bd2fd3bd0c9d76f30de1eb09f06f5b2c7a73769fe6ba418d46e7dc0`。按项目的 Spine 4.2 读取实际轨道为 **8733 / 4000 ms**，起始事件在 0 ms。原版 Lua 的排队调用读取骨骼本身，不用偏移表裁轨。R4 据实际轨道长度切循环。用户静帧用于对齐坐姿、碎玻璃和剪刀在卡片下方的延伸，具体取帧和构图仍需 Play Mode 审核。

### 覆盖与候选附件

- [逐皮肤 JSON](reference/skin-entrance/celebrate-inventory.json) 记录 73 套、每个 Spine 部件的两个轨道和事件时刻、表内音频和实际 v1 状态。73 套均至少有一层具备两个轨道。400908、40011103、40012303 各有一个部件保持 idle。404805、408304 各有一个 0 ms 的 `celebrate_idle` 轨道。38 套延迟。28 套有 EffectRoot，17 套有字面名为 `celebrate` 的根 Animator 状态。`400506` 的根状态名使用 `xiangyuanwu_wq_` 前缀。
- 两平台各 41 个本地 v1 附件的字节数和摘要均与公开目录一致。打开实际 Bundle 的 `entrance/<skin>`，再读取根 GameObject 的 Animator 状态表。17 个 celebrate 状态均齐全。v1 已含 40012803、40012903、40013003、40013103 的庆祝音效。一姬内置旧资产只有 greeting。
- 73 套原表均填了 `audio_celebrate`，其中 51 套骨骼对应轨道有音效事件。47 套缺事件引用所需的音频，包含一姬与 46 套可下载皮肤。406004 还需要一个循环事件音频，因此本地导出计划共补 **48 条 MP3**，其中 47 条进 **37 个 v2 角色附件／平台**。没有事件的 22 套保留原表路径记录。各候选角色保留该角色 v1 的所有皮肤入口，其余四个附件角色仍使用原 v1。三麻、四麻共享同一份角色资源，角色本体不用重建。
- 候选 Bundle 和目录写在 `build/skin-entrance/candidate-v2/`。客户端使用目录给出的附件版本和摘要，之后若目录另行获批准更新，启动就会按新摘要查找、校验并补齐 v2。R4 未发资源、未改公开 URL／摘要、未出 APK，也未提交或推送。`DEVELOPMENT.md` 由 Claude 接手更新。

### Claude 执行顺序

1. 将主工程本轮改过的 `CharacterIllustration.cs`、`CharacterVoiceTriggers.cs`、`LobbyController.SkinEntrance.cs`、`ResultCelebration.cs` 和 `.meta`、`ResultPresentation.cs`、`RiichiClient.Spectate.cs`、`SettlementAudio.cs`、`SkinEntranceAsset.cs`、`SkinEntranceVisual.cs` 和 `SkinEntranceBuild.cs` 同步到暂存工程。同步 `Assets/Resources/Majsoul/SkinEntrance/celebrate-settings.json` 和 `.meta`。把 `tests/SkinEntranceReview.cs` 及 `tests/SkinCelebrateReview.cs` 放到暂存工程 `Assets/Editor/`。本轮未修改 `CharacterPackService.cs`，在暂存工程保留既有 Saber 覆盖版本。
2. 沿用上文 `Invoke-SkinEntranceUnity` 函数和路径变量。暂存工程若缺 R3 的已导入资产，先运行上文 `SkinEntranceBuild.Import`，直接使用已缓存的 R3 `source/manifest.json` 与音频。随后运行以下命令。导入器复用 Asset 和 `.meta`，仅更新庆祝音频槽，候选目录保留 v1 URL 和摘要给内容未变的角色。

```powershell
& $entrancePython -I scripts/export-skin-entrance.py --celebrate-v2 --fetch-audio
if ($LASTEXITCODE -ne 0) { throw '检查 candidate-v2/audio-audit.json 中的 CDN 路径和大小写' }
Invoke-SkinEntranceUnity 'SkinEntranceBuild.ImportCelebration' 'StandaloneWindows64' 'r4-import.log'
Invoke-SkinEntranceUnity 'SkinEntranceBuild.BuildCelebrationWindows' 'StandaloneWindows64' 'r4-build-windows.log'
Invoke-SkinEntranceUnity 'SkinEntranceBuild.BuildCelebrationAndroid' 'Android' 'r4-build-android.log'

& $entrancePython -I scripts/character-packs.py finalize --kind entrance --build-root build/skin-entrance/candidate-v2 --candidate-in-place
if ($LASTEXITCODE -ne 0) { throw 'v2 candidate finalize failed' }
node scripts/sync-character-registry.cjs --check --entrance-dir build/skin-entrance/candidate-v2
if ($LASTEXITCODE -ne 0) { throw 'v2 candidate catalog check failed' }
& $entrancePython -I scripts/inventory-skin-celebrate.py --verify-candidate
if ($LASTEXITCODE -ne 0) { throw 'v2 bundle audio or Animator verification failed' }

foreach ($entranceSize in @('1600x900','1600x720')) {
    $env:YUNJIAN_SKIN_ENTRANCE_SIZE = $entranceSize
    $env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $entranceRepo "dist/previews/2026-12-05-skin-celebrate/fixtures-$entranceSize"
    Invoke-SkinEntranceUnity 'SkinCelebrateReview.Run' 'StandaloneWindows64' "r4-review-$entranceSize.log" -Play
}
$env:YUNJIAN_SKIN_ENTRANCE_SIZE = '1600x900'
$env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $entranceRepo 'dist/previews/2026-12-05-skin-celebrate/all-effects'
Invoke-SkinEntranceUnity 'SkinCelebrateReview.RunAllEffects' 'StandaloneWindows64' 'r4-review-all.log' -Play
```

3. `Run` 从终局 fixture 直接进入结算，使用实包验证尤贝尔 v1、爱丽莎 403206 v2 的延迟动画、两种席数、对方首位及段位页、静态、关闭动态、缺角色、观战。每 0.2 秒保存 PNG 和 JSON 中的席位、皮肤、Spine 轨道和时间、Animator、事件音效和首位语音实播时刻。`RunAllEffects` 用实际导入的 28 套效果逐套确认，输出截图、拼图及 JSON。重点对比 `reference/尤贝尔-终局首位-用户截图.webp`，找坐在碎玻璃上的画面核对画面 x≈1300/1900 的延伸，确认卡片文字和按钮仍在上层。完成后由 Claude 更新 `DEVELOPMENT.md`，写实际产物、日志及待测项。

### 命令行验证

- `scripts/inventory-skin-celebrate.py` 本地复核两平台实际 v1，并生成清单和 38 个延迟 ID。`scripts/export-skin-entrance.py --celebrate-v2 --plan-only` 生成 37 角色候选计划。
- `node --test --test-isolation=none tests/*.test.cjs` 通过 257 项。Python `-I -m unittest discover -s tests -p test_character_inputs.py` 通过 14 项。`scripts/test-character-voice-triggers.ps1` 通过 37 项。`node scripts/sync-character-registry.cjs --check` 通过。Unity 6000.6.4f1 Roslyn Runtime 142 个、Editor 85 个源文件编译退出 0，保留既有编译警告。
- CDN 音频下载、Unity 导入、Windows／Android 候选 Bundle 构建、双比例 Play Mode 截图和 Android 真机均未运行。前五项按上面的步骤由 Claude 接手，真机属于后续阶段。

### 逐皮肤覆盖表

骨骼列按清单的 `tracks` 顺序记录 `celebrate / celebrate_idle` 毫秒，`—` 为该层缺轨道。根列 `分支` 表示存在 EffectRoot，未定义字面名为 `celebrate` 的根状态。音频列保留 Dmap 路径，括号说明播放资源来源。


| 皮肤 | `key` | Spine (ms) | Delay | EffectRoot | `audio_celebrate` / `audio_celebrate_idle` |
| --- | --- | --- | ---: | --- | --- |
| 400107 | `yiji` | 8267/5333 | 0 | — | `YJ_SE_400107/celebrate.mp3` (Resources) |
| 400305 | `jianai` | 16333/8000 | 1 | — | `TTJN_SE_400305/celebrate.mp3` (v2) |
| 400306 | `jianai` | 7567/5333 | 1 | — | `TTJN_SE_400306/celebrate.mp3` (v2) |
| 400406 | `qianzhi` | 8000/8000 | 1 | — | `SSQZ_SE_400406/celebrate.mp3` (无事件) |
| 400505 | `xiangyuanwu` | 6667/6667 | 1 | — | `XYW_SE_400505/celebrate.mp3` (无事件) |
| 400506 | `xiangyuanwu` | 13000/8000; 13000/8000; 13000/8000 | 1 | 分支 | `xyw_se_400506/celebrate.mp3` (v2) |
| 400508 | `xiangyuanwu` | 16667/8000 | 0 | `celebrate` | `XYW_SE_400508/celebrate.mp3` (v2) |
| 400706 | `bamuwei` | 11500/8000 | 1 | — | `BMW_SE_400706/celebrate.mp3` (无事件) |
| 400709 | `bamuwei` | 14333/6000; 14333/6000 | 0 | — | `BMW_SE_400709/celebrate.mp3` (v2) |
| 400905 | `zeniya` | 9000/8000 | 1 | — | `ZNY_SE_400905/celebrate.mp3` (无事件) |
| 400907 | `zeniya` | 6800/4000 | 0 | — | `ZNY_SE_400907/celebrate.mp3` (v2) |
| 400908 | `zeniya` | —/—; 10433/5333 | 0 | 分支 | `zny_se_400908/celebrate.mp3` (v2) |
| 401004 | `kawei` | 10667/5333 | 1 | — | `KW_SE_401004/celebrate.mp3` (无事件) |
| 401105 | `sigongxiasheng` | 8833/8000 | 1 | — | `SGXS_SE_401105/celebrate.mp3` (无事件) |
| 401305 | `yizhilaikong` | 16000/10667 | 1 | — | `YZLK_SE_401305/celebrate.mp3` (无事件) |
| 401709 | `erzhigonghua` | 5667/3333 | 1 | — | `ezgh_SE_401709/celebrate.mp3` (v2) |
| 401906 | `xiaoniaoyouchutian` | 10667/5333; 10667/5333; 10667/5333 | 1 | — | `XNYCT_SE_401906/celebrate.mp3` (v2) |
| 401907 | `xiaoniaoyouchutian` | 8000/6667 | 0 | — | `XNYCT_SE_401907/celebrate.mp3` (v2) |
| 402005 | `wushilanyangcai` | 6000/6000 | 1 | — | `WSLYC_SE_402005/celebrate.mp3` (无事件) |
| 402104 | `lianggongxingshu` | 8000/8000 | 1 | — | `LGXS_SE_402104/celebrate.mp3` (无事件) |
| 402106 | `lianggongxingshu` | 7000/5333 | 0 | — | `LGXS_SE_402106/celebrate.mp3` (v2) |
| 402406 | `beijianshahezi` | 13333/13333 | 1 | — | `BJSHZ_SE_402406/celebrate.mp3` (v2) |
| 402407 | `beijianshahezi` | 5633/5333 | 1 | — | `BJSHZ_SE_402407/celebrate.mp3` (v2) |
| 402606 | `chutao` | 10000/6667 | 0 | — | `CT_SE_402606/celebrate.mp3` (v2) |
| 402704 | `yuejianshan` | 6000/8000 | 1 | — | `YJS_SE_402704/celebrate.mp3` (无事件) |
| 402904 | `huiyeji` | 8333/4000 | 1 | — | `HYJ_SE_402904/celebrate.mp3` (无事件) |
| 402907 | `huiyeji` | 8633/8000 | 0 | — | `HYJ_SE_402907/celebrate.mp3` (v2) |
| 403004 | `ruyuelian` | 7000/6667 | 1 | — | `RYL_SE_403004/celebrate.mp3` (无事件) |
| 403204 | `ailisha` | 6667/6667 | 1 | — | `ALS_SE_403204/celebrate.mp3` (无事件) |
| 403206 | `ailisha` | 13833/8000 | 1 | `celebrate` | `ALS_SE_403206/celebrate.mp3` (v2) |
| 403304 | `siqiqiansuili` | 6667/13333 | 1 | — | `SQQSL_SE_403304/celebrate.mp3` (v2) |
| 403805 | `fuji` | 7333/7333 | 1 | 分支 | `FUJI_SE_403805/celebrate.mp3` (v2) |
| 403807 | `fuji` | 7333/3000 | 0 | `celebrate` | `fj_se_403807/celebrate.mp3` (v2) |
| 404503 | `a37` | 8100/8000 | 1 | — | `A37_SE_404503/celebrate.mp3` (无事件) |
| 404505 | `a37` | 7333/5333; 2633/5333 | 1 | 分支 | `A37_SE_404505/celebrate.mp3` (v2) |
| 404603 | `jichuanxiang` | 4000/6667 | 1 | — | `JCX_SE_404603/celebrate.mp3` (无事件) |
| 404704 | `laien` | 16000/8000 | 1 | — | `LN_SE_404704/celebrate.mp3` (无事件) |
| 404803 | `senchuanlingzi` | 6333/8000 | 1 | — | `SCLZ_SE_404803/celebrate.mp3` (无事件) |
| 404805 | `senchuanlingzi` | 14167/8000; 6667/0 | 1 | 分支 | `LZ_SE_404805/celebrate.mp3` (v2) |
| 404806 | `senchuanlingzi` | 12700/5333 | 0 | — | `SCLZ_SE_404806/celebrate.mp3` (v2) |
| 405202 | `xiyuansiyiyu` | 8000/8000 | 1 | — | `XYSYY_SE_405202/celebrate.mp3` (无事件) |
| 405905 | `you` | 5600/2667 | 1 | 分支 | `Y_SE_405905/celebrate.mp3` (v2) |
| 405906 | `you` | 10000/2667 | 0 | — | `Y_SE_405906/celebrate.mp3` (v2) |
| 406004 | `zekesi` | 7267/10667 | 1 | — | `ZKS_SE_406004/celebrate.mp3` (v2) / `ZKS_SE_406004/celebrate_idle.mp3` (v2) |
| 406102 | `beiyuanlili` | 16000/16000 | 1 | — | `BYLL_SE_406102/celebrate.mp3` (无事件) |
| 406703 | `qingluan` | 16000/8000 | 1 | — | `QL_SE_406703/celebrate.mp3` (无事件) |
| 406704 | `qingluan` | 11167/6667 | 0 | `celebrate` | `QL_SE_406704/celebrate.mp3` (v2) |
| 406803 | `ruyuecaiyin` | 10000/3333 | 1 | — | `RYCY_SE_406803/celebrate.mp3` (无事件) |
| 406804 | `ruyuecaiyin` | 7500/5333 | 1 | — | `RYCY_SE_406804/celebrate.mp3` (v2) |
| 407404 | `lanxing` | 6833/2667; 6833/2667 | 0 | `celebrate` | `LX_SE_407404/celebrate.mp3` (v2) |
| 407602 | `dongchengxuanyin` | 6667/6667 | 1 | — | `DCXY_SE_407602/celebrate.mp3` (无事件) |
| 408304 | `yifu` | 10900/0; 12567/3000; 12567/3000 | 0 | 分支 | `yf_se_408304/celebrate.mp3` (v2) |
| 408404 | `linlang` | 9000/5333 | 0 | — | `LL_SE_408404/celebrate.mp3` (v2) |
| 409003 | `jiushi` | 12867/5333; 12867/5333 | 0 | — | `JS_SE_409003/celebrate.mp3` (v2) |
| 409203 | `ju` | 7600/2667 | 0 | — | `j_se_409203/celebrate.mp3` (v2) |
| 409502 | `nanfenghua` | 8000/8000 | 1 | — | `NFH_SE_409502/celebrate.mp3` (v2) |
| 409803 | `huayuqing` | 10600/3000 | 0 | — | `HYQ_SE_409803/celebrate.mp3` (v2) |
| 409903 | `huayubai` | 9333/2667 | 0 | 分支 | `HYB_SE_409903/celebrate.mp3` (v2) |
| 40010703 | `yuanxiao` | 11333/5333; 11333/5333 | 0 | `celebrate` | `YX_SE_40010703/celebrate.mp3` (v2) |
| 40010803 | `jiantongying` | 7233/8000; 16667/8000; 8600/8000 | 0 | `celebrate` | `JTY_SE_40010803/celebrate.mp3` (v2) |
| 40010903 | `yuanbanlin` | 11767/5333; 11767/5333 | 0 | `celebrate` | `YBL_SE_40010903/celebrate.mp3` (v2) |
| 40011003 | `saber` | 6933/2667; 6933/2667 | 0 | `celebrate` | `Saber_SE_40011003/celebrate.mp3` (v2) |
| 40011103 | `archer` | —/—; 22400/16000 | 0 | `celebrate` | `Archer_SE_40011103/celebrate.mp3` (v2) |
| 40011202 | `liyang` | 6667/3333; 6667/3333 | 0 | `celebrate` | `LY_SE_40011202/celebrate.mp3` (v2) |
| 40011203 | `liyang` | 9500/3333; 9500/3333; 8567/3333 | 0 | `celebrate` | `LY_SE_40011203/celebrate.mp3` (v2) |
| 40012203 | `tongren` | 9833/1667; 9833/1667; 9833/1667 | 0 | `celebrate` | `tr_se_40012203/celebrate.mp3` (v2) |
| 40012303 | `yasina` | 11000/4000; —/— | 0 | `celebrate` | `ysn_se_40012303/celebrate.mp3` (v2) |
| 40012403 | `lifa` | 9667/3000 | 0 | 分支 | `lf_se_40012403/celebrate.mp3` (v2) |
| 40012503 | `shinai` | 9333/4000; 9333/4000; 9333/4000 | 0 | 分支 | `sn_se_40012503/celebrate.mp3` (v2) |
| 40012803 | `fulilian` | 10667/5333; 10667/5333 | 0 | `celebrate` | `fll_se_40012803/celebrate.mp3` (v1) |
| 40012903 | `feilun` | 8500/2667; 8500/2667 | 0 | `celebrate` | `fl_se_40012903/celebrate.mp3` (v1) |
| 40013003 | `xiutaerke` | 13367/5333; 13367/5333 | 0 | 分支 | `xtek_se_40013003/celebrate.mp3` (v1) |
| 40013103 | `youbeier` | 8733/4000 | 0 | `celebrate` | `ybe_se_40013103/celebrate.mp3` (v1) |

## R5 · 真机附件与换装预览

2026-12-06 17:14（东京时间）

### 0.6.51 缺特效

- 覆盖安装实录里尤贝尔 40013103 有 Spine 动作，缺原版约 2.0–2.4 秒的刃边星光与碎冰白闪。Claude 的音频互相关中，原版与 `greeting.mp3` 的 NCC 为 0.867，手机为 0.028。星光和音效都依赖同一个 `SkinEntranceAsset`，两者一起缺失指向附件未就绪或未加载。0.6.51 的尤贝尔仍引用 v1。旧的 AssetDatabase 预览绕过了下载、校验和 Bundle 加载。
- 已找到两处会导致该现象的路径。三类下载原先没有共用空间查询，角色与附件的 `DriveInfo` 在 Android 上查到系统根目录 `/`，可能返回 0 或抛出未捕获的 `UnauthorizedAccessException`。修复前下载中也不算 pending，故存在 Spine 已开始、附件仍在传输的窗口。缺少该次真机日志，目前未确定实机命中哪条路径。
- `ResourceStorage.FreeBytes` 查询实际写入目录。Android 使用 `StatFs.getAvailableBytes()`，其它平台使用 `DriveInfo`。只对已知的正数空间不足提前失败，0 或查询异常交给实际写入。当前角色后台补齐、前台下载和校验均可进入 pending；大厅可见后最多等待 3 秒，独立的启动预热附件等待也上限 3 秒。结算复用同一加载链路，到应播时最多等待 3 秒，缺包或超时保留 Spine celebrate，当前一轮不插入晚到的特效。
- 角色资源行显示「进场附件下载中／校验中／待下载／失败：原因」，可按「重试附件」。诊断文件位于 `Application.persistentDataPath/skin-entrance-failures.jsonl`，约 16 KiB 上限，临界时从最新一条重写。每行只有角色 key、版本、阶段、经筛选的错误文本和带东京时区的时间。试装复现时可用此文件区分下载、摘要、Bundle 兼容及读取失败。
- 恢复了角色资源下载中四处写坏的中文。源码和交接通过 `apply_patch` 写入 UTF-8，生成的临时脚本使用显式无 BOM UTF-8。Node 严格解码运行时 C# 并扫描字符串字面量中的连续 `???`；本轮修改的 C# 也另查了连续问号和替换字符。

### 换装预览与原版额外动作

- 「选择服饰」右侧复用宿舍原有金边放大镜 `Resources/Majsoul/Characters/UI/sushe_enlarge_button.png`，80×80 设计单位、间距 20，以按钮中心纵向对齐。已解包出处见 `Characters/provenance.json` 的原 Android Sprite，pathID 为 `5355052990958164826`。按钮只在当前浏览的动态皮肤且本体已安装时出现，预览不会装备该服饰。
- 全屏层使用换装页 B0 构图及原有镜像，把人物适配到独立视口，控制区在视口外。待机持续 idle。进入大厅播 greeting 后接 1 秒 idle，再从头播。点击互动播 click，支持 click2 时逐轮交替，接 1.5 秒 idle。终局用 R4 的 `BeginCelebration` 和 `DrawFinal`，等所有有 celebrate 的层播完各自第一轮 celebrate_idle 再重播。EffectRoot 随动作更新，按现有附件监听 Spine 事件播放音效。
- 主动预览用独立 `CharacterIllustration` 打开动画，避免改动全局动态立绘偏好。音效走音效音量，进入时清掉既有角色语音队列。已声明的附件缺失时提示「进场附件未就绪，仅显示人物动作」，附件在非待机模式下从下一次循环起生效。关闭按钮和返回键均回到换装页，释放该层的 RT、相机、音源及附件 Bundle。
- 复核本地 Lua 与 73 套 Spine。6 套包含 `click2`，为 405202、406102、407602、409502、40011202、40011203。4 套含取得 UR 时用的 `greeting_init`，为 402104、402904、403204、404503。另有 `idle+celebrate`、`idle+celebrate+cidle`、`idle_celebrate_idle` 和 40012303 的 `idle+click` 等组合片段。预览使用对应的实际动作轨。
- 核对两平台当前目录的大小与 SHA-256 后直接读取本地发布对应字节。现有 click 音效只有 40012803、40012903、40013003、40013103。以下清单是已有 Spine 音效事件、原表有路径、当前客户端无对应音频的项目。要补全需新版附件，400107 一姬需补内置 Resources。
  - `click` 46 套：400107、400305、400306、400506、400508、400709、400907、400908、401709、401906、401907、402106、402406、402407、402606、402907、403206、403304、403807、404505、404805、404806、405905、405906、406004、406704、406804、407404、408304、408404、409003、409203、409502、409803、409903、40010703、40010803、40010903、40011003、40011103、40011202、40011203、40012203、40012303、40012403、40012503。
  - `click2` 3 套：409502、40011202、40011203。
  - Lua 有路径但 Spine 对应轨无事件的 `click` 共 22 套：400406、400505、400706、400905、401004、401105、401305、402005、402104、402704、402904、403004、403204、404503、404603、404704、404803、405202、406102、406703、406803、407602。`click2` 有 405202、406102、407602。逐皮肤路径、事件时刻和现有音频见本地工作文件 `build/skin-entrance/r5-audio/inventory.json`。R5 未生成、同步或发布任何新音频。

### 大厅与宿舍点击互动评估

大厅实际已存在左侧热区 `home-character-touch`，调用 `CharacterVoicePlayback.Interact` 播放 `lobby_normal`，动态立绘动作未接入；宿舍已有 Spine click 和语音。补齐两处的代码量较小，可复用 R5 单次动作、EffectRoot 状态和事件音效。联调重点是大厅 greeting 优先级、当前热区跟随可移动立绘、切换服饰或页面的资源释放、音效与原有语音节流，以及静态和缺件回退。两处互动改动待用户决定。

### 文件

- 下载和状态：`CharacterPackService.cs`、`CharacterPackService.Entrance.cs`、`CharacterResourceUi.cs`、`ResourceStorage.cs`（新，附 `.meta`）、`WardrobePackService.cs`。
- 大厅、结算与预览：`LobbyController.SkinEntrance.cs`、`LobbyController.Preload.cs`、`LobbyController.SkinPreview.cs`（新，附 `.meta`）、`LobbyController.Dorm.cs`、`LobbyController.cs`、`CharacterIllustration.cs`、`SkinEntranceAsset.cs`、`SkinEntranceVisual.cs`、`ResultCelebration.cs`、`RiichiClient.cs`。路径均相对 `unity/Assets/Scripts/`。
- 审核：`tests/SkinEntranceReview.cs`、`tests/SkinPreviewReview.cs`、`tests/skin-preview.test.cjs`。

### Claude 执行顺序

1. 将上列运行时文件按差异同步到 `build/phone-test-r24/stage/unity`，保留新脚本的 `.meta`。手工合并暂存工程 `CharacterPackService.cs`，保留 `LocalSaberPart` 与 `Asset`／`DisplayAsset` 两处覆盖调用。Codex 核对其未编辑的 SHA-256 为 `6CE7CC0B33848503F62E66C857F7343FD9C31869E87D12C6867445C31FD5CDFF`。把 `tests/SkinEntranceReview.cs`、`tests/SkinPreviewReview.cs` 和 R4 的 `tests/SkinCelebrateReview.cs` 放到暂存工程 `Assets/Editor/`，沿用 R4 本地素材、v1/v2 Bundle 和已生成的导入资源。已核对暂存工程 28 套 EffectRoot 的本地 `Entrance.asset` 均存在。
2. 从仓库根目录运行以下 PowerShell。审核入口都自行退出，须启用图形。

```powershell
$r5Repo = (Get-Location).Path
$r5Stage = Join-Path $r5Repo 'build/phone-test-r24/stage/unity'
$r5Build = Join-Path $r5Repo 'build/skin-entrance'
$r5Preview = Join-Path $r5Repo 'dist/previews/2026-12-06-skin-preview'
$r5Editor = 'D:\Unity\Lib\6000.6.4f1\Editor\Unity.exe'
$env:YUNJIAN_SKIN_ENTRANCE_REPO = $r5Repo
$env:YUNJIAN_SKIN_ENTRANCE_PACKS = $r5Build

function Invoke-R5Unity($entry, $log) {
    $unityArgs = @('-batchmode', '-projectPath', ('"' + $r5Stage + '"'),
        '-buildTarget', 'StandaloneWindows64', '-executeMethod', "YunJian.Riichi.Editor.$entry",
        '-logFile', ('"' + (Join-Path $r5Build $log) + '"'))
    $run = Start-Process -FilePath $r5Editor -ArgumentList $unityArgs -WindowStyle Hidden -PassThru -Wait
    if ($run.ExitCode -ne 0) { throw "$entry failed. See $log" }
}

foreach ($size in @('1600x900','1600x720')) {
    $env:YUNJIAN_SKIN_ENTRANCE_SIZE = $size
    $env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $r5Preview "transport-$size"
    Invoke-R5Unity 'SkinEntranceReview.Run' "r5-transport-$size.log"
    $env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $r5Preview "preview-$size"
    Invoke-R5Unity 'SkinPreviewReview.Run' "r5-preview-$size.log"
    $env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $r5Preview "missing-$size"
    Invoke-R5Unity 'SkinPreviewReview.RunMissing' "r5-missing-$size.log"
    $env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $r5Preview "result-$size"
    Invoke-R5Unity 'SkinCelebrateReview.Run' "r5-result-$size.log"
}

$env:YUNJIAN_SKIN_ENTRANCE_SIZE = '1600x900'
$env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $r5Preview 'overview'
$env:YUNJIAN_SKIN_PREVIEW_COUNT = '14'
foreach ($from in @('0','14')) {
    $env:YUNJIAN_SKIN_PREVIEW_FROM = $from
    Invoke-R5Unity 'SkinPreviewReview.RunAllEffects' "r5-overview-$from.log"
}
Invoke-R5Unity 'SkinPreviewReview.MakeOverview' 'r5-overview-sheet.log'
```

3. `transport-*/report.json` 使用 `RespectPreviewAvailability=true` 关闭 AssetDatabase 取件捷径，保留测试偏好隔离。用 `OverrideEntranceUrl` 从真实尤贝尔 v1 Windows 文件下载，分别注入异常与 0，检查下载状态、摘要和收据、同次大厅的 `SkinEntranceAsset`、音效及非透明 EffectRoot 像素，并覆盖后台失败日志及资源页重试。另检查 `preview-*/report-preview.json` 的 0.2 秒截图、动作名、EffectRoot 请求和 Animator 状态、事件音效、循环时刻与退出资源释放。缺件用例见 `missing-*/report-missing.json`。对看两比例的画面，核对服饰未更换，控制区和特效边缘均可见。28 套总览的四列依次对应四个页签，输出 `overview/contact-sheet.png`，核对两个分段报告共 112 个样本。

### Codex 验证

- `node --test --test-isolation=none tests/*.test.cjs` 259 项通过，`python -I -m unittest discover -s tests -p test_character_inputs.py` 14 项通过。Roslyn Runtime、Editor 及 `UNITY_ANDROID` 无 Editor 宏的 Runtime 均编译通过。Unity 播放、截图和 Android 真机本轮未运行。
- 本轮未修改 `DEVELOPMENT.md`、已发布资源目录或暂存 Saber 覆盖，未生成 APK，未提交、推送或发布。

### R5b · 放大预览与换装审核

2026-12-06 17:45（东京时间）

- 旧 R5 的尤贝尔待机可见范围未填满视口，进场揭幕阶段更明显。R5b 在首次取景时逐层读取两帧 96×96 的 Spine 待机透明度，合并实际有图像的区域，再换算并合入人物附近的 EffectRoot 网格与发射位置。镜头用同一组范围填满可用的一轴，两侧或上下留 24 设计单位。标题和页签在视口外，四个页签、循环重播与晚到的附件共用首次取景。场景级白闪和远处粒子不拉远镜头，仍按视口裁剪。进场揭幕自身的遮罩仍按原时间线变化。
- 四个页签都用原生蓝色可点击按钮。选中页签以金字和缩小的原生 `select_corner` 区分。播放 click2 的皮肤预览逐轮交替，区别于原版每次 50% 随机，方便看全两套动作。
- 旧 `checks/static-no-icon.png` 确实有空白立绘和卡片。原审核切页后只等一帧，但运行时走异步资产队列。本机核验了尤贝尔三套服饰的 F0 都引用本体包现有的 `full` 贴图。审核现在等实际重绘的立绘及可见卡片齐备，再输出 `checks/static-no-icon.png` 和动态 40013103 的 `checks/dynamic-with-icon.png`。报告记下两按钮的矩形，并断言放大镜为 80×80、距「选择服饰」右缘 20、垂直居中；也断言视口与控制区分离、四个页签的取景一致。
- `SkinEntranceReview`、`SkinPreviewReview`、`SkinCelebrateReview` 新跑的隔离客户端统一写入 `build/skin-entrance/r5-clients/<入口>/client-*`，含资源副本和失败诊断。预览输出中只写截图和报告。旧 `client-*` 目录由 Claude 清理。
- 同步主工程的 `CharacterIllustration.cs`、`CharacterFraming.cs`、`SkinEntranceVisual.cs`、`LobbyController.SkinPreview.cs`、`LobbyController.Dorm.cs` 及三个审核脚本。本轮直接更新主工程和交接，暂存工程待 Claude 同步。

Claude 沿用上节的 `Invoke-R5Unity` 与变量。将以下输出放在 R5b 子目录，便于与旧图对看。

```powershell
$r5bPreview = Join-Path $r5Preview 'r5b'
foreach ($size in @('1600x900','1600x720')) {
    $env:YUNJIAN_SKIN_ENTRANCE_SIZE = $size
    $env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $r5bPreview "transport-$size"
    Invoke-R5Unity 'SkinEntranceReview.Run' "r5b-transport-$size.log"
    $env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $r5bPreview "preview-$size"
    Invoke-R5Unity 'SkinPreviewReview.Run' "r5b-preview-$size.log"
    $env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $r5bPreview "missing-$size"
    Invoke-R5Unity 'SkinPreviewReview.RunMissing' "r5b-missing-$size.log"
    $env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $r5bPreview "result-$size"
    Invoke-R5Unity 'SkinCelebrateReview.Run' "r5b-result-$size.log"
}
$env:YUNJIAN_SKIN_ENTRANCE_SIZE = '1600x900'
$env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $r5bPreview 'overview'
$env:YUNJIAN_SKIN_PREVIEW_COUNT = '14'
foreach ($from in @('0','14')) {
    $env:YUNJIAN_SKIN_PREVIEW_FROM = $from
    Invoke-R5Unity 'SkinPreviewReview.RunAllEffects' "r5b-overview-$from.log"
}
Invoke-R5Unity 'SkinPreviewReview.MakeOverview' 'r5b-overview-sheet.log'
```

逐帧对看新版尤贝尔待机全身、1.2 秒刃边星光、终局斩击闪光及页签切换，确认放大后主体与主要特效边缘仍可见。查两种比例的 `checks/`，并在报告的 `wardrobe` 项核对贴图和按钮矩形。R5b 命令行验证为 Node 259 项、Python 14 项，以及 Roslyn Runtime、Editor 和 Android 条件编译均通过。新版 Unity 截图和视觉验收由 Claude 运行。

## R6 · 皮肤加载与预览手势

2026-12-08 01:25（东京时间）

### 诊断

- 整包淘汰可复现于代码路径。R5b 的 `LateUpdate → TrimCache` 把 `lastFrame < Time.frameCount` 的包列为候选，IMGUI 在重绘后才 Touch，跨帧一直可见的格子也会满足条件。Active、Dorm 和 Pin 是旧保护范围。真机片段可见约 2 秒和 6.5 秒附近有格子退回紫底，6.5 秒附近左侧还有空窗。旧包的 `Unload(true)` 会一起释放头像、卡片源、语音及 Spine。具体真机淘汰次数需要运行日志确认。
- 旧预算按未压缩 RGBA 计算。2048² RGBA8 单页 16 MiB，4–8 页为 64–128 MiB；实际受平台压缩格式、mip 和可读副本影响。服装页 F0 有两类路径，`waitingroom` 是单独贴图，不少 F0 直接使用 `full` 或 `reverse-full`。远坂凛三套 F0 都引用 `full`，单独把文件名含 `head` 的图留下仍会出现卡片空窗。
- 旧加载器同一时间仅发一个资产请求，Urgent 只能改排队顺序。运行中请求会一直占住队列，且旧宿舍预热被选中的大立绘时会继续催未显示的大厅角色。0.6.52 真机录像中约 1.75 秒看见换装点击反馈，约 2.87 秒默认卡充分显示，约 1.1 秒。该估读按约 0.125 秒抽帧，与下方同尺寸编辑器测试分开记。
- 旧取景只有 `PrepareGreeting` 完成各 Spine 层及贴图页后才测。没有看到半套 Spine 参与计算的代码路径。R5b 会将非主体 Spine 像素和 EffectRoot 邻近网格／发射位置算入取景，后者单轴最多给原 Spine 范围增加约 28% 宽、12% 高。R5b 1600×900 存档中「命运之夜」菱形约高 590/715 像素，人物约高 420/715 像素。两个范围都值得对看，单凭旧截图无法给每项留白归因。R6 报告同时记下主体、全部 Spine 像素与加 EffectRoot 的估算范围。 [R5b 待机截图](../dist/previews/2026-12-06-skin-preview/r5b/overview/40010903/tab-0.png)

### 实现

- `CharacterPackService.cs` 和新增 `CharacterPackService.Display.cs` 把淘汰下沉到单资产。当前帧、上一帧和 Pin 的资产免淘汰。显示中的动态件逐帧 Touch 实际使用的 atlas、skeleton 和页图。淘汰按体积降序，再按最久未用排序，每帧最多释放六个对象。Spine 页淘汰只会使对应服装的 rig 过期，下一帧释放已失效的材质和渲染目标。仍有缓存资产的 Bundle 保持打开，超过 32 个时只关闭没有缓存资产的闲置句柄。实际删除或完整性失效仍走整包释放。已经交给语音播放端的实际 AudioClip 保留到排队上限与播放时长结束，包含旧地址回退的语音。
- 可选包预算分为 128 MiB 的大资产和 64 MiB 的头像、表情及卡面；均为软上限。按 Unity profiler 返回的原生分配估算，缺少结果时以贴图尺寸、文本字节或 PCM 估算回退。大资产超过预算只回收大资产，显示或 Pin 的工作集可以暂时超限。预算不包含内置 Resources、动态合成 RT、EffectRoot、句柄开销和所有请求峰值。原生 Bundle 资产用 `Resources.UnloadAsset` 单独卸载。F0 共用源时从同一份加载结果生成长边至多 1024 的卡面，单张至多约 4 MiB，继续用原 F0 坐标、裁剪和翻转，原始 full 可独立卸载。立即重显复用同一份卡面，另有 120 帧的离屏预热重试冷却。 [Unity 单资产卸载](https://docs.unity3d.com/6000.6/Documentation/ScriptReference/Resources.UnloadAsset.html) [原生内存估算](https://docs.unity3d.com/6000.6/Documentation/ScriptReference/Profiling.Profiler.GetRuntimeMemorySizeLong.html)
- 两个头像、表情和文本请求名额，一个 F0 源名额，一个大图名额。可见任务升级 `AsyncOperation.priority`，换装页中央卡优先于相邻卡，再到其他可见卡和预热。一个角色只打开一次 Bundle，同地址合并；原生请求发出后仍可能在同一名额内等待。可见任务运行时，集成预算从 Low 至少提高到 BelowNormal，通常为 4 ms 共享上限。切换宿舍角色时按当前、默认、其他服装排预热，过时的选配预热让位。按需同步的内置图不在点击切换时被整批预读。 [Unity 异步集成预算](https://docs.unity3d.com/6000.6/Documentation/ScriptReference/Application-backgroundLoadingPriority.html)
- 宿舍将上一张保留到新静态图或 Spine 能画出，再开始 0.18 秒过渡。动态页加载期间可先用新静态图；动态齐备后接管。大厅也保留上一张等新立绘。方案保留按默认服装显示内置目录头像的已有设计，未安装角色和真正首次冷加载仍可能使用目录图。
- 动态预览在统一坐标里合成两帧待机 Spine 的透明度，取主体连通区域和附近有足够覆盖面积的区域。1× 留 24 设计单位并填满受限制的一轴。保留独立 viewport 裁剪，EffectRoot 不决定相机，附件迟到也不会重算取景。双指中心作缩放锚点，抬起一指后可继续平移；限制偏移使主体内部仍在视口内。支持双点复位、Windows 滚轮和左键；输入按 `GUI.matrix` 逆变换。标题、关闭、状态说明和页签独立绘制并沿用原点击区域。换页签保留手势状态，重新打开恢复 1×。

### 逐处排查

| 位置 | 影响及处理 |
| --- | --- |
| 大厅主立绘与卡面 | 主立绘沿用 R5 的附件与 greeting 计时，缓存尚未命中时接续上次已显示的图。启动允许已有的大厅和房间卡面预热，头像预热改低优先级。 |
| 宿舍格子、排序及详情 | 格子和排序共用可见 bighead 高优先级缓存。详情 bighead 从同步读改异步；表情仅请求滚动窗内的图。宿舍左侧和装扮转场共用有保底的绘制入口。 |
| 换装页 | 选中角色时预热全套 F0；当前／相邻／其余可见卡分三档。共用 full 的 F0 走独立卡图。 |
| 房间卡／房间选角与装扮／RoleSelection | 房间暖计划与网格改查卡面缓存，保留已有房间 Pin。选角、随机列表、房间角色／服装面板共用可见头像路径；横向皮肤弹层跳过裁剪区外卡片。牌桌等独立装扮图标来自自己的资源包。 |
| 对局桌面、结算头像、最近对手 | 桌面和结算头像共用高优先级 smallhead，自定义头像原路径保留。最近对手 smallhead 优先加载；资料卡一次取 F0，再用于各裁剪条。 |
| 观战 | 接到首帧即请求已安装皮肤的桌面头像，之后由桌面共用路径 Touch。切换视角沿用同一缓存。 |
| 表情 | 对局表情气泡及面板的可见项走独立小图名额。表情列表仍按实际滚动范围请求。 |
| 终局首位 | 出现终局页前预热 B2 安全图，动态优先加载后再接管；附件等待与首位演出规则沿用 R4/R5。 |
| 牌局和牌横幅、役满演出、开局卡和吃碰特效 | 和牌横幅和役满演出的 RawImage 在播放期间 Touch 原地址，役满的 L0 加入已有进桌预热。开局卡和吃碰图已经拷贝到自己的合成图。 |
| 动态皮肤预览层 | 独立 Pin、可见 Spine/贴图调度、一次取景、固定 viewport 和手势变换；附件保持异步。 |
| 资源管理页 | 角色资源行与下载对话框用内置目录头像，装扮资源行用装扮图标，无需打开角色皮肤本体。安装、删除与附件重试仍由原入口处理。 |

### Claude 审核入口

1. 从 R5b 暂存工程复制 `Assets`、`Packages`、`ProjectSettings` 到独立的 `build/skin-entrance/r6-clients/stage/unity`，沿用原来的图形、附件导入资源和本地 Saber 覆盖。先仅加入 `tests/SkinLoadingReview.cs` 和配套 `.meta` 到 `Assets/Editor/`，保留 R5b 的 `SkinEntranceReview.cs`。先运行两种尺寸的 baseline。之后在这份副本同步 R6 源码与审核脚本。R6 前的原暂存 `CharacterPackService.cs` SHA-256 实测为 `D94E75C3D8C97C5249360F0A849F97EAF9A0B4AF1367256D431C49B35D994B80`。
2. 合并 Saber 覆盖时保留 `LocalSaberPart<T>`。`Asset<T>` 中第一行的调用仍在 `CharacterPackService.cs` 中插入，`DisplayAsset<T>` 中第一行调用现在插入 **`CharacterPackService.Display.cs`**，在解析 owner、检查缓存和排队之前。四角色和换装时间测试都用真实 Windows 本体 Bundle。取景审核使用本体与本地已发布摘要匹配的附件，Saber 仍带暂存工程约定的第 2 层覆盖。
3. 运行以下命令。第一轮为 baseline，同步 R6 后运行第二轮。三入口都自行退出，启用图形。审核的隔离本体、收据和诊断写在 `build/skin-entrance/r6-clients/<入口>/client-*` 中。

```powershell
$r6Repo = (Get-Location).Path
$r6Build = Join-Path $r6Repo 'build/skin-entrance/r6-clients'
$r6Stage = Join-Path $r6Build 'stage/unity'
$r6Out = Join-Path $r6Repo 'dist/previews/2026-12-08-skin-loading'
$r6Editor = 'D:\Unity\Lib\6000.6.4f1\Editor\Unity.exe'
$env:YUNJIAN_SKIN_ENTRANCE_REPO = $r6Repo
$env:YUNJIAN_SKIN_ENTRANCE_PACKS = Join-Path $r6Repo 'build/skin-entrance'

function Invoke-R6Unity($entry, $section, $size) {
    $env:YUNJIAN_SKIN_ENTRANCE_SIZE = $size
    $env:YUNJIAN_SKIN_ENTRANCE_OUT = Join-Path $r6Out "$size/$section"
    $r6Args = @('-batchmode', '-projectPath', ('"' + $r6Stage + '"'),
        '-buildTarget', 'StandaloneWindows64', '-executeMethod', "YunJian.Riichi.Editor.$entry",
        '-logFile', ('"' + (Join-Path $r6Build "$size-$section.log") + '"'))
    $run = Start-Process -FilePath $r6Editor -ArgumentList $r6Args -WindowStyle Hidden -PassThru -Wait
    if ($run.ExitCode -ne 0) { throw "$entry ($size) failed" }
}

foreach ($size in @('1600x900','1600x720')) {
    Invoke-R6Unity 'SkinLoadingReview.RunBaseline' 'baseline' $size
}
# 在独立副本同步 R6 文件，再运行下面一轮。
foreach ($size in @('1600x900','1600x720')) {
    $env:YUNJIAN_R6_BASELINE_REPORT = Join-Path $r6Out "$size/baseline/loading-baseline.json"
    Invoke-R6Unity 'SkinLoadingReview.Run' 'loading' $size
    Invoke-R6Unity 'SkinPreviewReview.RunLoadingFraming' 'framing' $size
}
```

- `loading-r6.json` 包含同一段选中远坂凛、等待约 1 秒、打开换装的帧数与毫秒，及切到默认服饰后新全身图出现的时间。有 baseline 时记录节省的帧数及毫秒。各轮是独立的客户端缓存；操作系统文件缓存和编辑器帧率仍会影响实测。检查两张换装截图。常规和大资产压力轮按福姬 → 青鸾 → 远坂凛 → 花语青切换；从四个已显示皮肤头像开始，每帧检查头像对象、紫底回退和左侧绘制。压力轮将大资产预算设为 1 字节并隔离小图预算，要求实际淘汰 Spine 和 full、深色目录头像零回退、卡面对象保持、可见淘汰及立即预热重载为零。报告保留两轮的重载和淘汰路径。复看真实可见格子仍在滚动区域内。
- `report-loading-framing.json` 包含「命运之夜」、福姬「缘结祈岁」、青鸾「夏风吹拂」、尤贝尔「于遥远之地」及 Saber「命运之夜」的 1× 待机和进场截图。另有远坂凛 1×、2×、拖动后三张。审核以屏幕触点注入重排手指、移动中点、极限平移、页签区触点、双击复位和关闭重开。核对背景板与人物、两种比例下的裁剪、最大偏移仍看得见人物，以及标题和按钮的位置。复跑 R5b 的预览／缺件与 R4 结算入口时同样把数据放 R6 客户端目录，做法是在隔离副本调用对应入口前将 `SkinEntranceReview.ClientPath` 的 `r5-clients` 替成 `r6-clients`。

### 文件与验证

- 主缓存与显示通路在 `unity/Assets/Scripts/` 的 `CharacterPackService.cs`、`CharacterPackService.Display.cs`（附 `.meta`）、`CharacterRoster.cs`、`CharacterIllustration.cs`、`CharacterFraming.cs`、`CharacterVoices.cs`、`LobbyController.Dorm.cs`、`LobbyController.Wardrobe.cs`、`LobbyController.Preload.cs`、`LobbyController.RoomCharacters.cs`、`LobbyController.RoleSelection.cs`、`LobbyController.RecentOpponents.cs`、`LobbyController.PlayerInfo.cs`、`TableRenderer.cs`、`TableEmotes.cs`、`RiichiClient.Spectate.cs`、`ResultCelebration.cs`、`WinCutIn.cs` 和 `YakumanCinematic.cs`。预览变更在 `LobbyController.SkinPreview.cs` 和 `SkinEntranceVisual.cs`。审核在 `tests/SkinLoadingReview.cs`（附 `.meta`）和 `tests/SkinPreviewReview.cs`。既有 `tests/RoomCacheR14Review.cs` 改查实际房间卡图，`tests/RoomFeedbackR12Review.cs` 改查大立绘在头像队列清空前开始加载。
- 本轮 `node --test --test-isolation=none tests/*.test.cjs` 259 项、`python -m unittest discover -s tests -p test_character_inputs.py` 14 项通过。Roslyn Runtime、Editor、Android 条件编译及 R5b 基线审核源码编译均通过。Unity 未运行，两尺寸截图、编辑器前后数字、GPU 内存与触摸体验待 Claude 审核及真机复验。需重点核对 Unity 实际回收后重新访问原始 Bundle 地址、F0 贴图的透明度与色彩，以及 Android 并行上传峰值。公开资源目录、原暂存工程和 `DEVELOPMENT.md` 保留原状。
