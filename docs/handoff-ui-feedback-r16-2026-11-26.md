# 宿舍外框与添加电脑按钮反馈 R16

时间：2026-11-27 00:02（东京时间）。基线main `8b13658a9d58488e230cff3405b9c9ef4d1a93c0`。本轮只做本地修正，没有暂存、提交、推送或修改已公开的0.6.45 Release；保留两份旧APK的既有删除和历史未跟踪文件。

## 当前交付状态

[本地APK安装包](../dist/yunjian-riichi-unity-0.6.46.apk) · [SHA-256](../dist/SHA256-yunjian-riichi-unity-0.6.46.txt)

本地APK **0.6.46 / 94** 已生成，373,566,474字节，SHA-256 `81a11907695bc4e6ab8c6db8a638321d1409167ed323f8f53ada2f69f2f2f21c`。八组实际包内容检查与v1／v2、独立API23 v1、原证书、16KB对齐通过。

- [36秒实际界面预览](../dist/previews/2026-11-26-ui-feedback-r16/装扮界面与新增电脑-修正预览.mp4)：两种比例，共720帧完整解码；请求等待章节仅减慢播放，画面均来自Unity实际渲染。
- [宿舍截图](../dist/previews/2026-11-26-ui-feedback-r16/宿舍装扮-完整外框.png)、[房间截图](../dist/previews/2026-11-26-ui-feedback-r16/房间装扮-完整外框.png)、[手机宽屏](../dist/previews/2026-11-26-ui-feedback-r16/手机宽屏-宿舍装扮.png)、[按钮采样对比](../dist/previews/2026-11-26-ui-feedback-r16/添加电脑-按钮逐帧对比.png)。
- [检查证据](reference/ui-feedback-r16/verification.json)。Android真机、双机联机未测。

## 界面修正

用户明确选择“预设列收进外框内”。宿舍和房间装扮共用`RoomCustomizationLayout.WardrobeFrame`及`DrawWardrobe`，统一为1830×889.6设计单位，按安全区域等比缩放、居中。预设分页、中间分类和右侧图标都位于同一个完整金框内，移除原来的外侧悬空分页列与大块留白。

1—10号预设根据视口等比适配，完整可见，保留原版金色选中分页与绿色使用标记，不裁掉第8项，也不必再滚动寻找第10项。预设名字保持只读；没有清除原来保存的名字和装扮。

“使用”恢复原版`Majsoul/Wardrobe/UI/btn_bright`素材与原版节点246.45×82.08尺寸；当前使用中的预设变灰。原来误用的`bf_popout`内容面板不再作为按钮背景。分类与按钮之间保留空隙。宿舍与房间现在也共用分类行绘制；物品、标题、预览、下载与选中逻辑仍共用R15实现，房间静态预览范围未扩大。

## 闪灰与点击处理

旧R14只排除了后台轮询；`addBot`仍属于`CommandBusy`，`RoomCustomizationAllowed`据此选用灰色按钮。另一个拦截在通用`Hit`，即使只让画面保持金色，点击仍会被忽略。

`RiichiClient.Send`现在记录当前`requestOperation`，`RoomCustomizationBlocked`区分请求：增添／填充／移除电脑、角色／资料同步可以继续调整外观；准备、开局、准备状态、离开及其他未明确安全的请求仍锁定。发送完成后清除操作记录，失败沿用原有错误处理。

`RoomCustomizationAllowed`与`LobbyController.Hit`采用相同分类。只有“调整装扮”入口及已打开的装扮页可以在安全请求期间继续交互，底层房间按钮仍由原来的GUI遮罩和忙碌规则拦截。外观改选继续走R14的`characterSelectionDirty`合并队列，请求完成后发送一次；资源准备开始则取消过期改选。没有允许并发网络请求。

## 验证

- Unity 1600×900：175项通过；1600×728：175项通过，共350项。
- 每种比例检查分页、分类、图标与按钮均在完整外框内，分类与按钮不重叠；验证1—10号预设选择、使用／使用中、预览、房间改选同步。
- 采用本机回环HTTP固定公开DTO回复，真正走`LobbyCommand → Send → UnityWebRequest`，没有用手动设置Busy替代请求。实际发送三次`addBot`、一次`kick`、再添加并等待时选菲伦，两次`character`及一次`prepareResources`。这是网络运输／界面验证，不是实际双机或完整引擎对局。
- 每种比例采样添加／移除过程24帧，加上空闲基线共25张按钮裁图，SHA完全一致，金色像素占比保持不变。第26张是开局准备，金色像素占比为0，正确显示灰色锁定。
- 排队的实际HTTP载荷保留`character=feilun`，请求结束后发出；开局准备等待时与回复后均禁止改装扮。
- Python资源输入14项通过。JS引擎与AI未变，本轮未重跑Node。
- 本机测试进程设置`NO_PROXY=127.0.0.1,localhost,::1`以使回环请求直接访问测试监听器，避免开发环境代理返回502；没有改生产网络配置。早期失败的调试录像不作为最终证据。

## 文件与复现

- 运行时代码：`RiichiClient.cs`、`LobbyController.cs`、`LobbyController.RoomCustomization.cs`、`LobbyController.Wardrobe.cs`、`LobbyController.WardrobeShared.cs`、`RoomCustomizationLayout.cs`。
- 测试入口：`tests/UiFeedbackR16Review.cs`，附加`-r16Wide`运行宽屏；输出目录通过`YUNJIAN_R10_OUT`指定，仓库根通过`YUNJIAN_R10_REPO`指定。仅测试使用回环8765端口和独立YunJianReview玩家配置。
- 最终实景目录：`build/ui-feedback-r16/final-review-4/`与`wide-review/`，保存完整检查、按钮逐帧裁图、请求日志和未包装录像。开头仍出现编辑器Search索引既有异常，最终运行均退出0，没有据此宣称真机通过。
- 构建：`scripts/build-ui-feedback-0646.ps1`、`tests/Release0646Build.cs`、`scripts/verify-ui-feedback-apk.py`。构建工程Saber覆盖仍为`d9932fd079cbc77c07b14308956b6d3fa34484f7b0b9addbc28086e9e97454e0`，禁止用主工程CharacterPackService覆盖。

下一步：在手机覆盖安装0.6.46，连续添加／移除电脑、等待时改角色和装扮、开始资源准备，确认触控和另一台同步；如需更新GitHub源码或Release，按用户后续明确指令执行。原0.6.45包保留。
