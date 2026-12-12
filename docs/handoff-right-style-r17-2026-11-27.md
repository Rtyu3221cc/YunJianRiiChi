# 按用户右图恢复装扮布局 R17

时间：2026-11-27 00:47（东京时间）；基线main `8b13658a9d58488e230cff3405b9c9ef4d1a93c0`。用户最新指示“为什么不按右边的来？”要求以右侧原版房间装扮为准，取代R16把十个预设压缩到完整外框内、使用中改灰的错误解释。R16文档和0.6.46包保留作历史，不能作为当前样式要求。

## 交付

本地APK **0.6.47 / 95**，373,562,378字节，SHA-256 `9b13c7aeac62585bcaa2b8c9968852fa7f824e84f21a8dc102450596c27f1fe6`。实际包九组内容检查、v1／v2、独立API23 v1、原证书与16KB对齐通过。

[APK](../dist/yunjian-riichi-unity-0.6.47.apk) · [SHA-256](../dist/SHA256-yunjian-riichi-unity-0.6.47.txt) · [右图与实际画面对照](../dist/previews/2026-11-27-right-style-r17/右图参考与实际界面对照.png) · [36秒实际运行预览](../dist/previews/2026-11-27-right-style-r17/装扮界面与新增电脑-修正预览.mp4) · [证据](reference/right-style-r17/verification.json)。

本轮没有暂存、提交、推送或改动GitHub Release。原0.6.45、0.6.46及工作区历史改动保留。Android真机、双机联机尚未测试。

## 样式与代码

直接复用原版`RoomCustomization/layout.json`节点及原有素材，不再另造三列布局。宿舍与房间调用同一套装扮绘制：

- 外框恢复1581×889.6，位置由原节点确定；左侧预设列在主内容框旁，恢复229×102分页、105.42行距，能滚动到第9、10项，首屏不会强行压进十项。
- 选中预设使用原版大金色分页，正在使用的预设保留绿色勾；两者独立。
- “使用”与“使用中”均为原版246.45×82.08金色按钮；使用中只禁止重复点击，不再灰化。没有使用内容面板充当按钮。
- 分类恢复680×570原视口、130.2行距；图标恢复140×140卡片、133原内图尺寸、163横纵间距、原版边框与选中角标；手型仍留名字显示空间。
- 类型标题、预览眼睛、横线、分类图标和外框均取原节点。保留既有预览能力：宿舍预览、房间五类静态预览。预设名称继续遵守此前要求只读，无改名铅笔入口。
- 仅变动`LobbyController.Wardrobe.cs`、`LobbyController.WardrobeShared.cs`、`RoomCustomizationLayout.cs`的运行时布局；版本设置更新为0.6.47 / 95。没有改资源源文件、网络协议、规则或AI。

R16添加电脑不闪灰的三个代码文件`RiichiClient.cs`、`LobbyController.cs`、`LobbyController.RoomCustomization.cs`按修正前摘要核对完全未变。安全请求时仍可打开装扮并排队改选；开局资源准备仍锁定外观，没有开放并发发送。构建工程`CharacterPackService.cs`的Saber覆盖保持`d9932fd079cbc77c07b14308956b6d3fa34484f7b0b9addbc28086e9e97454e0`，不要用根工程覆盖。

## 验证与限制

- 1600×900和1600×728分别193项，共386项Unity实际绘制／交互／回环HTTP检查；分页滚动到10、选中与使用、房间同步、两处预览和按钮状态通过。
- 两种比例各采样24帧添加／移除电脑等待画面，加空闲基线共25帧，按钮像素摘要全部相同；准备时第26帧正确显示灰色。实际走`UnityWebRequest`，用本机TCP固定公开DTO回复，不是实际另一台手机或完整对局。
- 真正发送三次addBot、一次kick、再次addBot、两次character和一次prepareResources；等待时选菲伦的载荷在排队后正确发出。测试进程设置NO_PROXY以直连本机，未改生产代理。
- 测试为独立玩家配置；用真实目录图标及原版装备名组成与右图一致的预设2。截图中的资源可用状态由Editor预览模式模拟，不代表下载／安装了这些装扮包；没有为截图重新下载资源包。预览模式在Awake完成后开启，避免验证协程对模拟安装文件做哈希。
- Python资源输入14项通过。JavaScript规则、AI未改变，未重跑Node。九组APK报告都绑定新包同一SHA；构建源码与截图审查源码摘要一致，Editor回环服务器及探针未进入APK。
- 录像36秒／720帧全部解码，标明请求等待慢放，使用真实Unity画面。对照图只裁剪并等比缩放参考及实景；没有绘制替代游戏UI。
- 最终两个Editor运行退出0；日志仍有Unity Editor Search索引既有异常，未作为功能或真机通过依据。早期调试失败输出不作为最终证据。

## 复现与下一步

`tests/RightStyleR17Review.cs`为Editor入口`YunJian.Riichi.Editor.RightStyleR17Review.Run`；加`-r17Wide`运行宽屏。使用`YUNJIAN_R10_REPO`、`YUNJIAN_R10_OUT`指定仓库及输出，回环8765端口。最终证据在`build/right-style-r17/final-review`及`wide-review`。

构建用`scripts/build-right-style-0647.ps1`与`tests/Release0647Build.cs`；`scripts/verify-right-style-apk.py`检查实际元数据、Editor探针排除及源码一致性。闭环审核保存在`build/right-style-r17/final-audit.json`。下一步手机覆盖安装0.6.47，确认触控滚动、连续添加／移除电脑、改选排队和另一台同步；GitHub更新等待新的明确指令。
