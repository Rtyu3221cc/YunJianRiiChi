# 牌谱与回放交接

## 阶段一

2026-12-09 00:39 东京时间 · Codex 实现，待 Claude 审核。

宿主采集、终局封存与补领、Node 投影、六份夹具及 Unity 本机存储已接通。阶段二可以直接读取 `PaipuStore.Default.List()`，阶段三以 `tests/paipu-projector.cjs` 和本文末尾的投影清单为准。

### 改动文件

| 文件 | 职责 |
| --- | --- |
| `app/src/main/assets/engine.js`、`unity/Assets/Plugins/Android/riichi-host.androidlib/assets/engine.js` | 发牌与真人／AI 共用动作记录、座位变更、听牌差量、终局归档、凭据校验。两份逐字节一致。 |
| `unity/Assets/Scripts/RoomProtocol.cs` | `PaipuRequest`、`PaipuReply`、当前席位的可领取场次提示 `RoomView.paipuMatches`。 |
| `unity/Assets/Scripts/RiichiClient.Session.cs`、`RiichiClient.Paipu.cs` 及其 `.meta` | 实时更新及恢复后领取。校验回包与当前会话，在收到现有本机结算后附加 PT。 |
| `unity/Assets/Scripts/PlayerRecord.cs` | 给有本机 PT 结算的新战绩绑定稳定场次键，供断线或重启后查询原变动。 |
| `unity/Assets/Scripts/PaipuStore.cs` 及其 `.meta` | 本机 gzip、摘要索引、收藏、淘汰、截断检测、恢复及只读加载。 |
| `tests/paipu-projector.cjs`、`tests/paipu.test.cjs` | 独立投影及实际宿主逐事件、逐视角的对照，另测结算、补领和故障回滚。 |
| `tests/paipu-games.cjs`、`tests/generate-paipu-fixtures.cjs`、`tests/fixtures/paipu/` | 固定种子 AI 对局、指定有效牌山、可重复生成的六份 gzip 夹具。 |
| `tests/paipu-store-check/` | 在独立 .NET 进程编译并执行实际 `PaipuStore.cs`，用替身提供 Unity JSON 和磁盘环境。 |

### 领取协议与存档

通过现有 `POST /api` 发送 `{"op":"paipu","token":"…","roomId":"…","matchSeq":1}`。成功回包为 `{ok:true,ownSeat,paipuJson}`，其中 `ownSeat` 为零起算绝对座位，`paipuJson` 为完整 v1 JSON 文本。客户端直接压缩文本入库，Unity 的 `JsonUtility` 只读摘要 DTO，混合类型动作元组留给回放解析器。HTTP 请求及回包使用已有宿主桥。此阶段的 Java 和 JAR 采用接手时的工作区文件，未重编。

| 错误码 | 条件 |
| --- | --- |
| `PAIPU_DENIED` | 观战凭据、无有效真人席位、电脑、已离席或旧凭据，以及终局后才取得本座凭据。 |
| `PAIPU_GONE` | 已关房、房间身份变化、场次超出最近两场、场次尚未封存。 |
| `PAIPU_UNAVAILABLE` | 该场已经终局，开局早于本功能且缺少完整日志。 |

宿主在终局给余下供托定归属并算完名次后，保存记录及当时在座真人凭据。领取同时校验终局凭据与当前席位。途中接替且留到终局的真人可领整场，AI 代打且未离座的真人仍持有凭据。归档跟随房间快照，可跨宿主重启和再战，房主 `close` 或 `leaveMatch` 清空房间时随房间消失。记录文本没有席位凭据、房间码、玩家 ID 或最近对战名片。

恢复实时会话后，客户端从 `paipuMatches` 补领已经进入再战的场次。本人终局也会直接尝试领取。每场最多三次，瞬时网络或存储失败等到后续轮询，间隔至少 1.2 秒。明确错误码结束当前尝试。在途响应提交前核对会话代数、地址、房间、本人席位及凭据。现有正文件校验成功时可跳过再次下载。观战、编辑器预览路径和本地回放读取均与领取入口隔离。

### v1 整场与小局

本机文件为 UTF-8 JSON 的单成员 gzip。夹具保存宿主原文，正式本机文件在根对象加 `local`。所有座位、局号和墙位置从零起算，`handSeq`、`matchSeq` 为宿主单调序号。时间字段是 Unix 毫秒。牌码固定两个字符，例如 `p0` 为赤五筒，`p5` 为普通五筒。

| 根字段 | 含义 |
| --- | --- |
| `v` | 格式版本，当前为 1。 |
| `roomId`、`matchSeq` | 房间 `audioRoom` 与场次序号，组合形成稳定场次键。 |
| `startedAt`、`endedAt` | 整场开局与整场终局时间。 |
| `rules.n`、`rules.rounds` | 3 或 4 座，东风 1、半庄 2、四风 4。 |
| `rules.category`、`rules.start` | `friend`、`ranked` 或 `competition`，以及起始点数。 |
| `rules.initialDealer`、`rules.red`、`rules.aiLevel` | 首庄绝对座位、赤牌设置、房间电脑强度。 |
| `seats`、`replacements` | 开场资料按绝对座排列。中途换人或离座后永久转电脑的资料追加到 `replacements`。身份编号索引到 `seats.concat(replacements)`。 |
| `hands` | 按 `handSeq` 排列，每小局完整。连庄时 `round` 可重复。 |
| `standings` | `seat/place/score/identity` 为座位、1 起算名次、最终得点、终局身份编号。统计为 `riichi/wins/tsumo/dealIns/highest`。其中 `wins - tsumo` 可得荣和次数，`highest` 是宿主大牌等级字串，空串代表无该档。立直次数沿用现有战绩统计的宣告口径，立直是否成立由动作 `r` 表达。 |
| `local` | 正文件本机摘要 `ownSeat/hasPt/pt/favorite`。`hasPt` 区分无数据与真实零 PT。 |

身份项含 `name/bot/character/skin/avatar/wardrobe/title/titleId/hasProfile`。头像框在 `wardrobe.headFrame`。头像沿用宿主的 JPEG data URI 或空串。三麻／四麻 `rank3/rank4` 各有 `level/stars`，取开局或接手时的公开等级或电脑等级。魂天等级的 `stars` 为零。三个接管字段 `auto/autoReason/takeoverMask` 可原位更新。正常对局中的资料上报及本机段位变化不改冻结身份。本人 PT 来自本机 `PlayerRecord` 的同场结算。升级前无场次键的战绩及未在本机发生的结算无法补出 PT。其他席位没有 PT 字段。

| 小局字段 | 含义 |
| --- | --- |
| `handSeq/round/dealer/honba/sticks` | 小局序号、当前局号、庄家、开局本场与供托。 |
| `scores` | 未发生本局动作时各座点数。 |
| `dealtAt`、`audioStart` | 发牌时间、发牌前的全局音效游标。 |
| `layout`、`wall` | 布局版本 1，整副牌顺序拼成字符串。牌张按两个字符切分。位置 0–3 岭上，4–8 宝牌指示，9–13 里宝牌指示，随后按绝对座位各 13 张，其余活墙。活墙从末端消费。 |
| `events`、`result` | 小局事件序列及该局结果。结算数据挂在小局上，事件 `f` 决定它何时进入桌面状态。 |

### 动作与显示差量

统一元组为 `[tag,args,waitChanges,soundTimes,version]`。`version` 是记录时宿主版本，一次事务内部的多个事件可同值。连续性和跳转定位使用 `handSeq` 与小局内事件下标。一个请求可依次记录弃牌、无人响应、摸牌等多帧。

| 标记 | `args` | 投影效果 |
| --- | --- | --- |
| `i` | `[]` | 各座 13 张，庄家为当前行动座，第一张宝牌指示可见，当前小局音效列表清空。 |
| `m` | `[seat,source,wallIndex,deadFillIndex]` | `source` 为 `normal/kan/nuki`。牌取 `wall[wallIndex]`。普通摸与北补消费这张活墙牌。杠从岭上摸，同时把 `deadFillIndex` 指向的活墙末张移入王牌，活墙仍只减 1。其余摸牌的 `deadFillIndex` 为 null。首个 `m` 也为庄家补 `openingHand` 和「开局」日志。 |
| `d` | `[seat,tile,tsumogiri,riichiLevel,riverIndex,waiting]` | 切牌，写 `last` 和牌河，打开弃牌响应。立直等级 0、1、2 表示普通切牌、立直、两立直。牌河元组索引零起算，`waiting` 可为空。 |
| `k` | `[kind,seat,tile,meld,waiting]` | `kind` 为 `ankan/kakan/nuki`，拔北的 `meld` 为 null。宣告更新 `pending`，手牌、副露、宝牌及北数仍处于宣告前。 |
| `p` | `[seat,replyId]` | 响应座位从 `pending.waiting` 移除。宿主选定的结局在后继事件，跳过推断响应优先级。 |
| `r` | `[seat]` | 立直成立，扣 1,000 点、供托加 1，生成两条音效。立直棒的音效 ID 是 `riichiOrder`。 |
| `c` | `[kind,seat,meld,meldIndex,from,riverIndex,doraIndex]` | `kind` 为 `chi/pon/minkan/ankan/kakan`。提交副露，更新行动座和待响应。被取走的牌河条目保留并置 `called`。自杠的 `from` 为本人、`riverIndex` 为 null。成立的杠同一事件翻开 `wall[doraIndex]`，吃碰的 `doraIndex` 为 null。 |
| `n` | `[seat]` | 拔北成立，从该座手牌移走一张北，归零其 `drawn` 并增加累计拔北数。 |
| `s` | `[seat,identityOrControl]` | 整数选取新的身份对象。对象值只覆盖三个接管字段。此事件保留分数、牌和局面。 |
| `f` | `[remainingSticks]` | 进入局结果，应用整局 `delta` 并把供托置为宿主算出的值，清除响应。按 `result.details` 顺序发各赢家音效。终局同时装入根 `standings` 和规则。 |

`waitChanges` 每项为 `[seat,furiten,details,waiting]`。只记相比该座上一事件可显示状态发生变化的项，发牌事件初始化全部座位。明细为 `[tile,remaining,flags,ronHan,tsumoHan,yakumanRon,yakumanTsumo]`，`flags & 1`、`flags & 2` 分别表示荣和及自摸有役。剩余枚数、振听、番与役满数均用宿主 `waitInfo`，无需本机重新计数或评分。摸牌中的提示取切回摸入牌后的基准手牌，与宿主 `waitDetails` 一致。`waiting` 在对局中是原始 `waits` 是否非空，若为真则取明细的牌码序列。结果中的明细统一为空，`waiting` 改用原始 `waits` 的牌码数组。

`soundTimes` 按顺序保存本事件新音效时间。其余字段由动作、当前游标和结果恢复。分别生成 `discard`、`riichi` 或 `double-riichi`、`riichi-stick`、`chi/pon/kan/nuki`、`ron/tsumo`。弃牌音效 `riverIndex` 从 1 起算，副露 `meldIndex` 从 0 起算，北音效的 `nuki` 是累计值。音效 ID 从 `audioStart` 递增。桌面 `audioEvents` 保留本小局最近 24 条。

`result` 保存 `title/delta/matchOver/repeat/draw/details`，按需有 `abort/abortHand/drawDetails/nagashi`。`abortHand` 给座位和揭示牌，`drawDetails` 给各座 `seat/tenpai/tiles/waits`，`nagashi` 是流局满贯的座位数组，空数组可省。赢家项包括 `seat/from/winSource/tiles/tile/melds/nuki/ura/yaku/limit/score`。自摸的 `from` 为本人，其余 `winSource` 可为 `discard/kakan/ankan/nuki`。`tiles` 去掉自摸和牌张，荣和时原手牌也不含和牌张。役为 `name/han/yakuman`，分数为 `fu/fanshu/damanguan/defen/delta`。每位赢家的 `score.delta` 保留原支付向量。局 `delta` 已合成双响、流局或终局供托，可以直接入账。姓名、`ron` 与原格式手牌字符串由投影恢复。流局的旧字段 `revealed/tenpai` 同理从手牌与 `drawDetails` 恢复。

### 本机索引与故障恢复

运行时根目录为 `Application.persistentDataPath/paipu/`。正文件命名为 `<roomId>-<matchSeq>.json.gz`，`index.json` 存 `v:1` 与 `matches`。摘要包含规则、结束时间、本人座位、四项统计及各座姓名、得点、等级、最高大牌和名次。收藏及 PT 可从每个正文件的 `local` 找回。先写入并刷新临时文件，再换入正文件，更新索引后淘汰并刷新索引。两次重命名之间旧文件保存在 `.bak`，供崩溃后恢复访问。

正文件上限 100 场，包含收藏。超限以终局时间最旧的非收藏为首个淘汰目标，同时间以稳定键排序。`TrySetFavorite` 在第 56 场返回提示。重复领取保留同键已有记录和收藏。读取验证 gzip 尾标的 CRC32 与展开长度，跳过损坏场次，重新领取可覆盖同键损坏文件。列表扫描正文件可修复丢失或损坏的索引。`TryRead` 只读，回放接它即可。编辑器的默认存储落在本进程唯一的临时子目录，验证和预览不会碰正式存档。

### 实测

本机 Windows、Node 24.21.0，使用固定种子的正常强度 AI。记录包含真实宿主快照及等待差量。半庄有 4 次同局连庄。JSON、gzip 和 HTTP JSON 为实际 UTF-8 字节数。快照峰值来自宿主保存回调，均值与峰值单独计量动作后的 `JSON.stringify(s)`，计时不包含写盘与 WebView 传输。表里的 gzip 夹具不带本机 `local`。

| 夹具 | 小局／重复局号 | JSON B | gzip B | HTTP JSON B | 快照峰值 B | 序列化均值／最大 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `yonma-east-01.json.gz` | 6／2 | 36,520 | 7,732 | 40,292 | 49,501 | 0.189／0.556 |
| `yonma-east-02.json.gz` | 6／2 | 38,449 | 8,081 | 42,415 | 53,894 | 0.193／0.665 |
| `yonma-south.json.gz` | 12／4 | 75,564 | 14,683 | 83,132 | 92,794 | 0.352／1.477 |
| `sanma-east.json.gz` | 4／1 | 17,851 | 4,107 | 19,859 | 31,393 | 0.099／0.380 |
| `yonma-pao.json.gz` | 1／0 | 6,521 | 1,606 | 7,353 | — | — |
| `unknown-cosmetics.json.gz` | 3／0 | 16,212 | 3,813 | 17,998 | 29,569 | 0.095／0.229 |

包牌场按指定牌山真实执行鸣牌和自摸，大三元支付向量为 `[48000,0,0,-48000]`。另外五份由 AI 驱动。素材用目录中的一姬、Saber、青鸾、吉川响等角色与真实皮肤、桌布、牌面、立直棒和头像框。回退夹具只在导出时替换第一座的 `character/skin/wardrobe.tileFace`。

### 验证

| 实际运行 | 结果 |
| --- | --- |
| `node --test --test-isolation=none tests/*.test.cjs` | 272 项通过，含 13 项牌谱测试。 |
| `node tests/generate-paipu-fixtures.cjs` | 六份 gzip 已生成，统计见上表。 |
| Codex 运行时 Python `-m unittest discover -s tests -p test_character_inputs.py` | 14 项通过。 |
| Codex 运行时 Python `build/paipu-reference/check-roslyn.py` | Unity 6000.6.4f1 Roslyn 编译 Runtime 147 份源文件、Editor 84 份源文件，均退出 0。脚本沿用 `build/spectate-roslyn.py` 的响应文件与暂存工程引用方法，产物位于 `build/paipu-reference/roslyn/`。 |
| `dotnet run --project tests/paipu-store-check/PaipuStoreCheck.csproj --artifacts-path build/paipu-reference/dotnet-r2 -- build/paipu-reference/store-check` | 184 项通过。覆盖 100／55、按结束时间淘汰、补领重复、并发写入、零 PT、gzip 截断、索引重建、缺空间及换入中断。 |
| `Get-FileHash` 两份 `engine.js` | SHA-256 同为 `6fa431bebf66b977be3b4548a8a836bdc04020b02a49e8afe1fee75e5a648eab`。 |

逐事件对照覆盖宣言牌双响、加杠被抢、国士抢暗杠／抢北、正常拔北、跨座四杠流局、包牌、连庄、余供托、退出与中途换人、存档失败、重启、再战、关房、旧快照与拒绝领取。固定种子三麻 AI 场对每个事件重投全部视角，并在返回成功的实际请求／AI 步后对照最后一帧。对比范围显式排除在线心跳、玩家准备确认、网络事务加一后的版本、输入选项与判定候选 `discardHints`、依赖候选弃牌的 `yakumanIndicator`、实时计时、凭据、房间资源协商、实时档案更新、表情与近战同步字段。开局冻结资料及座位控制变化仍参与投影对照。

### 已知限制

- 本轮运行了本机 Node、.NET 和 Roslyn。Unity 场景、Android 真机、WebView 大响应放大与写盘延迟未实测。.NET 存储检查的 JSON 替身使用 `System.Text.Json`，Unity 运行时使用 `JsonUtility` 读取摘要。
- 宿主保留两场终局，且关房会丢失尚未补领的记录。客户端已写入的记录跟随本机存储。极端长局的 HTTP 数据仍通过单个 JSON 回包，实测上界为本表样本。客户端限制单个正文件解压后的 JSON 为 16 MiB。
- 夹具覆盖缺素材输入。默认资源选择、回放跳转、暂停、巡导航、牌山可视化和结算表现由阶段三接入并用 Unity 实际验证。

### 阶段三 C# 投影对照清单

1. 用 `roomId/matchSeq/handSeq/事件下标` 定位。重本场时 `round` 可以重复。任意视角切换保持事件位置，随后重建视角相应的手牌、听牌、外观和巡锚点。
2. 按布局 1 拆墙。庄家首摸只有一个 `m`。牌山按原始位置索引标记配牌、活墙已用位置、岭上与补进王牌的活墙张，索引比牌码更能区分重复牌。
3. `hand` 是含 `drawn` 的集合。保持赤牌与普通五各自计数。按万、筒、索、字和牌阶排序，同为五时赤牌在前。吃碰后 `drawn=null`，其他视角只交付 `count`。
4. 用 `d` 重建原始牌河和 `last`。保留被鸣走牌的下标和 `called`，立直宣告旗与摸切旗各自保存。由 `r` 单独扣点并发棒，宣言牌被荣和时没有 `r`。
5. 保留原副露字符串、横放符号与副露索引。吃碰明杠从本人手牌消耗未被方向符标记的数字。暗杠消耗四张，加杠只消耗末尾新增牌并原位替换原碰。
6. 杠与北在 `k` 只宣告，`c/n` 才成立。被抢跳到 `f`，牌、副露、指示牌和北计数保留宣告前状态。四杠流局出现在后续切牌后，按实录停在结算。
7. `m` 使活墙减一，杠用岭上索引和活墙移入王牌的索引。宝牌由 `c.doraIndex` 加入，三麻桌面显示实录的 `m1` 指示张，现有提示已按其指向 `m9` 算好。
8. 按座合并 `waitChanges`，空差量延续旧值。展示有役标记、剩余枚数、振听、番数与役满数。清空结果的 `waitDetails`，保留该结果帧实录的原始 `waits`。
9. 每次先更新状态和目标牌，再交付已有音效。处理弃牌索引的 1 起算、原副露索引的 0 起算、北的累计序号和赢家来源。重新定位、回退、跳局、跳巡或换视角时静默清游标与动效，继续正播时只发实际越过的事件。
10. 按 `f` 应用整局 `delta`。逐赢家支付箭头用各自 `score.delta`，终局数值用最终名次对象，含已分配的供托。荣和手牌、流局揭示、杠抢及包牌依实录重建。
11. 用身份切换记录和冻结等级恢复角色皮肤、称号、装扮和席位控制。未知、未安装资源走默认回退。PT 只给本机 `local.ownSeat` 且 `hasPt=true`。
12. 回放读取 `TryRead`，渲染走独立只读会话。确认正播、跳转、回退和切视角到同一事件得到同一 `RoomView`，且网络请求、本机牌谱写入、战绩和最近对战写入均为零。


## 阶段二 · 大厅牌谱

2026-12-09 01:08 东京时间 · Codex 实现，Claude 负责 Unity 预览审核。

大厅 `btn_paipu` 打开本机牌谱。页签为「總覽／段位／友人／活動／收藏」，活動对应 `competition`，房间标题显示「比賽場」。收藏星更新正文件，收藏页同步刷新。页面在进入、换页签、收藏操作和回放返回时读取一次 `PaipuStore.Default.List()`，筛选、展开、滚动和绘制使用内存摘要。日期使用本机时区，最近一週含今天及前六个日历日，最近一月从同日往前一个月起算。名次和人数支持多选，组间取交集。只选三人时 4 位会移出草稿。

### 改动文件

| 位置 | 职责 |
| --- | --- |
| `unity/Assets/Scripts/LobbyController.cs` | 大厅第四按钮路由、室内背景与原有转场接入、列表加载 Tick、筛选和提示弹层接入。 |
| `unity/Assets/Scripts/LobbyController.Paipu.cs` 与 `.meta` | 本机索引缓存、收起和展开卡片、分页签、收藏、筛选和滚动。查看前用 `TryRead` 检查正文件，通过后调用 `client.EnterPaipuReplay(summary)`。`public ReturnToPaipu()` 恢复页签、已确认筛选、按场次键保存的展开项和滚动位置。 |
| `unity/Assets/Resources/Majsoul/Paipu/` 与 `Paipu.meta` | 4036 的 14 张牌谱图，4256 的 `flower_nei`，各自的导入设置与 `source.json`。 |
| `tests/PaipuListReview.cs` | 1600×900、1600×720 预览和逐帧采样，带 `report.json`。 |
| `build/paipu-reference/stage2/` | 本机抽帧、节点清单、对照图、位图及字库检查、Roslyn 响应文件与日志。 |

### 原版与本页坐标

参考视频按旋转元数据转成 2374×1080，用解码帧的 PTS 取时间。Prefab 坐标以下按 1920×1080 设计画布，Node 的 `anchoredPosition` 保留其锚点坐标系。

| 部位 | 4035 节点与尺寸 | 本页 |
| --- | --- | --- |
| 顶部和内页边框 | `top` 高 160。`content/bg` 锚在水平中心及顶部，左上角偏移 `(-637.5,-153)`，1529×870。`BtnFilter` 为 90×90，中心偏移 `(299,445)`。`collect_limit` 为 260×57，`(478.1,444.2)`。 | 复用室内顶部和边框。列表边框设计坐标 `(319,153,1531,870)`，列表裁剪区 `(367,201,1400,773)`，宽屏从画布中心平移。漏斗和收藏计数移到列表右上。 |
| 页签与滚动 | `tabs/{All,Rank,Friend,Activity,Match,Collect}` 高约 123，Y 轴间距 124。`Scroll View` 宽 1454，`Templete` 宽 1400。`scrollbar` 锚点偏移 `(723.7,0)`，滑块节点 38×39。 | 五个 242×105 页签沿 Y 轴每 124 排布。右缘 5 pt 金线和 36 pt 樱花滑块可拖动。 |
| 收起卡 | `SimpleInfo/p0..p3` 为两列，列距 665、行距 57.7。`bg_folded` 977×149。`Top/Name` 的 SimHei 为 32，`Top/Date` 为方正正中黑 26，姓名 SimHei 28，点数 38×0.75。参考收起帧的首卡从约 Y=203 到 413，次卡从 435 起，卡距约 22。 | 卡宽 1400，收起高 214，卡距 20。名次、昵称、点数、大牌各自留列。用 `ownSeat` 高亮，三人局留下第四格。 |
| 展开卡 | `DetailInfo` 宽 1400，`Titles` 高 50。`bg_expanded_3/4` 为 977×237／286。参考四人展开帧第一卡约 Y=203 到 607，次卡约 Y=635。 | 三人高 340、四人高 410，0.20 s 内平滑调整。沿用本项目冻结徽章和星位，正 PT 为青色、负 PT 为灰色，取现有段位详情配色。 |
| 筛选 | `UI_PaipuFilter/root/bg` 1698.92×957.68，`FilterScroll` 1400×640。`Date` 高 140，`Rank/BigHu/Mode` 各高 100。 | 使用云间日麻共用弹框，1350×710。日期的四个快捷项直接排列。确认后生成逐个可移除的标签。 |

### 时间与素材

- 进入视频约 1.14–1.16 s 大厅开始退场，约 1.29–1.31 s 大厅按钮收完，1.34–1.35 s 室内页及樱花开始出现，1.899 s 首批卡片出现。页内加载可见约 0.54 s。长视频约 4.46 s 已在切换「段位」加载，约 5.05 s 出列表。本页进页加载 0.54 s、换页签 0.60 s。
- 退出视频 3.07–3.10 s 左上有点击效果，约 3.28 s 列表消失，3.35 s 见大厅回场。页面换景顺序与现有友人页一致，绝对时长有偏差。本页沿用共用节奏，进入延迟 0.18 s、页层淡入 0.16 s、背景淡入 0.28 s。退出页层淡出 0.12 s，0.167 s 后回大厅，室内背景淡出尾段 0.40 s。
- `source.json` 列出 15 张新增图的 APK 条目、容器、包号、pathID、边缘与 SHA-256。PNG 对照包内 Sprite 解码结果。UI 绘制通过现有 `Texture2D` 路径，导入设置与最近对手页一致，关闭 mipmap，Clamp。共用毛笔字、SimHei、方正正中黑、昵称回退字体和 Profile 段位图直接复用。
- 空态采用页内居中灰字。页签以本项目的深色底、金边及左侧选中短线绘制。筛选用共用弹框和展开的固定选项。大牌文字用方正正中黑与暖红色，缩窄日期和查看周围的横向留白以适配本机列表。

### 实际验证

| 命令或检查 | 结果 |
| --- | --- |
| `node --test --test-isolation=none tests/*.test.cjs` | Node 24.21.0，272 项通过。 |
| Python `-m unittest discover -s tests -p test_character_inputs.py` | 14 项通过。 |
| Python `build/paipu-reference/stage2/check-paipu-assets.py` | 15 张图尺寸、SHA-256、导入配置通过。18 个新 GUID 互异。三个字体共 153 个字体与字符组合通过 cmap 检查。 |
| Python `build/paipu-reference/stage2/check-roslyn.py` | Unity 6000.6.4f1 Roslyn，Runtime 151 份、Editor 86 份均退出 0。Editor 含 PaipuListReview.cs 与 PaipuReplayReview.cs，Runtime 用阶段三真实接口。 |
| Unity Play Mode／Android | 留给 Claude 跑 Unity 预览，Android 真机未测。cmap 检查与 Unity 的 `Font.HasCharacter` 分开。 |

### Claude 预览

将 `tests/PaipuListReview.cs` 放到审核用 Unity 工程的 `Assets/Editor/`，使用包含阶段二、三代码和资源的同一份快照。审核副本应位于仓库内，脚本会向上查找 `tests/fixtures/paipu/`。下例从仓库根执行，`$reviewProject` 指向已准备好的审核工程。使用带 Game View 的 Unity Editor，不能使用 `-batchmode` 或 `-nographics`。

```powershell
$unityExe = 'D:\Unity\Lib\6000.6.4f1\Editor\Unity.exe'
$reviewProject = (Resolve-Path 'build/paipu-list-review/stage/unity').Path
$reviewOut = Join-Path $PWD 'build/paipu-list-review'
$env:YUNJIAN_PAIPU_LIST_PREVIEW = Join-Path $reviewOut '16x9'
& $unityExe -projectPath $reviewProject -executeMethod YunJian.Riichi.Editor.PaipuListReview.Run -paipuListExit -logFile (Join-Path $reviewOut '16x9.log') | Out-Host
$env:YUNJIAN_PAIPU_LIST_PREVIEW = Join-Path $reviewOut '20x9'
& $unityExe -projectPath $reviewProject -executeMethod YunJian.Riichi.Editor.PaipuListReview.Run -paipuListWide -paipuListExit -logFile (Join-Path $reviewOut '20x9.log') | Out-Host
```

脚本从六份 gzip 夹具生成校验副本。场别、结束日期及一条累計役滿标签为审图构造，正文件写入输出目录下独立的 `store-<GUID>`。报告逐项断言并执行固定文案的 `Font.HasCharacter`，截图覆盖进出逐帧、加载、页签、收起及展开、三人卡、高亮、两档大牌、收藏开关和上限、筛选与标签、回放返回、损坏提示及两种空态。审核时逐张对照列表图片，另外手动操作一次鼠标滚轮、触屏拖动和滚动条，脚本的中段截图通过设定 `NativeScroll.Offset` 定位。

## 阶段三 · 离线回放牌桌（Codex 实现，Claude 接手完成）

2026-12-09 东京时间。Codex 在写完回放逻辑后额度耗尽（恢复约 05:06），交接节未写，以下由 Claude 补写，并记录 Claude 接手后的修改。

### 改动文件

| 文件 | 职责 |
| --- | --- |
| `unity/Assets/Scripts/PaipuReplayer.cs` 与 `.meta` | C# 回放器：按 v1 牌谱逐事件生成与宿主同格式的 `RoomView`（任意视角）、局／巡锚点、`WallAt` 三段牌山着色。 |
| `unity/Assets/Scripts/RiichiClient.Replay.cs` 与 `.meta` | 独立回放会话：读盘、投影、预热角色与装扮、加载／退出、静默跳转与正向派发、切视角、收藏、前后台。 |
| `unity/Assets/Scripts/RiichiClient.ReplayUi.cs` 与 `.meta` | 回放 UI：原版控制条、局／巡列表、牌山面板、右上收藏／设置／退出、「工具列」开关、加载画面（无进度条）。 |
| `RiichiClient.cs`、`RiichiClient.Spectate.cs`、`TableEffects.cs`、`TableRenderer.cs`、`WardrobeCatalog.cs`、`ResultPresentation.cs` 等 | 只读表现层与观战共用（`PresentReadOnlyTable`、`TickReadOnlyResult`、`DrawReadOnlyWaits`）；`RoomView.replay` 标记使 `TableEffects` 不丢弃长暂停后的事件，`WardrobeRuntime.Item` 对回放显式回退默认装扮。 |
| `unity/Assets/Resources/Majsoul/Replay/` 与 `Replay.meta` | 原版素材，见 `source.json`。 |
| `tests/check-paipu-replay.cjs`、`tests/paipu-replay-check/` | C# 回放器与 Node 投影器逐帧对照（独立 .NET）。 |
| `tests/PaipuReplayReview.cs` | Unity 预览与断言入口。 |

### Claude 接手后的修改

- **素材改回原版**：Codex 的控制条是自绘矢量图标（`Controls.png`），加载图是 ImageGen 生成的两张风景图，违背用户「素材从雀魂 APK 提取、尽量还原」的要求，已删除。改用 APK：4200 `UI_Replay`（`replaybox`、`text_bg`、`vline`、`fastforward`、`forward`、`next`、`play`、`pause`、`b_set`、`expand_button_bg`、`chang_bg`、`xun_list_bg`、`xun_item_bg`），4252 `replay_collect`／`replay_collect_dark`，4256 `bar_flower`，以及 2880/2881 `extendRes/loading/common` 的 `newyear_loading` 小人（左、中、右各取 6 张，桌子 2 张，按牌谱键稳定随机组合）。参考录像里的全屏联动插画为服务器下发，不在 APK 内，因此加载画面用原版通用的「小人围桌」构图。抽取脚本 `build/paipu-reference/stage3/claude-extract.py`、`claude-textures.py`、`claude-install-replay.py`。
- **布局**：控制条按 4199 `UI_Replay/root`（1211×124、0.9 倍）的子节点偏移绘制：牌山 −501.8、上一局 −363.4、局 −245.6、下一局 −132.4（镜像）、上一巡 −14、巡 110.8、下一巡 230.7（镜像）、上一步 358.6、播放 448.8、下一步 538.8（镜像），分隔线 −424.8／−74.7／292.4。文字为深棕色毛笔字压在橙色 `text_bg` 上。右上三钮沿用观战位置和间距；左侧扳手竖条与左下「工具列 ON/OFF」（同「聽牌提示」开关画法）按参考 f021 位置。加载画面按 4253 `UI_Loading`：`newyear_loading` 四块的左上锚点与尺寸，`tips2` 在 y=900、30 号、浅青色，`progress2` 为整画布宽白线＋樱花，百分比 34 号白字。牌山面板加不透明底，去掉 Codex 加的「起手／活牆／王牌」小标题（参考没有），三段各自换行。
- **缺素材崩溃**：`TableRenderer.CreateEffectStick` 在立直棒装扮模型加载失败时抛异常，整张牌桌停止渲染、立直棒动效丢失（审核里 `liqi_goldbar` 未安装时复现）。现改为记警告并回退默认立直棒。`WardrobePackService.Preload`／`Load` 在包文件已丢失时删除 `.ok` 会因目录不存在抛 `DirectoryNotFoundException`，使回放加载永远停在加载画面，现忽略该 IO 异常；回放预热另外包了一层，预热失败只跳过缓存。
- **测试修正**：`PaipuReplayReview` 把电脑座当成本人座（存储拒绝），改用全真人夹具 `yonma-pao` 的 1 号座验证非零座位与 PT；牌山「本人起手 13 张」断言在本人是庄家时应为 14 张；立直断言拆成三条便于定位。

### 实际验证（Claude 运行）

| 检查 | 结果 |
| --- | --- |
| `node --test --test-isolation=none tests/*.test.cjs` | 272 通过。 |
| Python `-m unittest discover -s tests -p test_character_inputs.py` | 14 通过。 |
| `node tests/check-paipu-replay.cjs` | C# 与 Node 12,226 个座位帧一致；回退、巡锚点、牌山不变式通过。 |
| Unity 暂存工程 `PaipuReplayReview.Run`（1600×900） | 64 项通过，网络请求 0、本机记录写入 0、牌谱文件未被改动。 |
| Unity 暂存工程 `PaipuListReview.Run`（1600×720） | 467 项通过（含固定文案 `Font.HasCharacter`）。 |
| 完整流程录制 `tests/PaipuShowcase.cs` | 1,287 帧（30 fps），编码为 `dist/previews/2026-12-09-paipu-replay/牌谱与回放-完整流程预览.mp4`，全部帧解码通过。 |

最终回归（列表／回放 × 16:9／20:9）结果见 `DEVELOPMENT.md`。**Android 真机未测**；客户端在真实对局终局后经 `paipu` 请求领取牌谱这一步只有 Node 协议测试，没有在 Unity 或手机上跑过真实对局。

### 预览入口

`tests/PaipuShowcase.cs` 放入审核工程 `Assets/Editor/`，设 `YUNJIAN_PAIPU_SHOWCASE` 为输出目录，执行 `YunJian.Riichi.Editor.PaipuShowcase.Run`（不加 `-batchmode`），帧输出在 `frames/`；`build/paipu-reference/stage3/encode-showcase.py <frames> <mp4>` 编码。

## 阶段二返工（Claude）

Codex 的阶段二返工任务因额度耗尽未改动文件，Claude 按审核意见自行修改 `LobbyController.Paipu.cs`：页签改用原版 4126 `tab_choose`／`tab_unchoose`（按参考 20:9 位置、1.19 倍、黄绿毛笔字 0.549/0.714/0.373）；标题改为「段位場・四人東」，中点单独占一个字宽；页内「載入中」樱花改为绕自身中心旋转（原 `RotateAroundPivot` 未计画布缩放，花偏到文字下方）；展开卡右下显示翻转的 `list_unfold`（▲）；滚动条滑块改用 3951 `scrollpoint`；本人行改用 4036 `list_at_the_bottom` 尖头底条；段位星放大、四项统计按参考收紧到约 80 间距。新增素材已追加到 `Paipu/source.json`。筛选弹框仍为项目共用弹框样式（参考录像没有该画面），列为已知差异。

## 用户预览反馈（2026-12-09 10:21）

用户看完预览后指出：回放加载画面不应有进度条，观战用的扳手工具栏也不应出现在回放里。据此修改（覆盖上文「布局」里关于扳手与 `progress2` 的描述）：

- `RiichiClient.ReplayUi.cs`：删去左侧扳手竖条（`replay-wrench`），只保留左下「工具列」开关；加载画面只画小人围桌图和「正在整理牌桌...／正在進入大廳...」，不画白线、樱花与百分比。加载时长与进度计算不变（审核钩子仍读取 `LoadingReplayProgress`）。
- 不再使用的 `b_set.png`、`xun_item_bg.png`、`bar_flower.png` 及其 `.meta` 已从 `Resources/Majsoul/Replay/` 删除，`source.json` 同步去掉三条（36 → 33）。
- `tests/PaipuReplayReview.cs`：新增「Replay has no spectator wrench tab」断言，隐藏工具列改由左下开关触发。

验证（Claude 实际运行）：Unity 暂存工程 `PaipuReplayReview.Run` 16:9（1600×900）与 20:9（1600×720）各 65 项通过，网络请求 0、本机记录写入 0。16:9 第一次运行时 Unity 编辑器在重新导入资源阶段于 UIElements 渲染内部崩溃（审核尚未开始），重跑通过。重新录制 `PaipuShowcase`（1,287 帧，全部解码），覆盖预览视频、02–05 关键截图与「对照-牌桌」图。输出在 `build/paipu-reference/stage4/`。

## 第二轮用户反馈（2026-12-10 01:55）

用户指出：①工具列底框素材不对；②加载界面应与进牌桌／预览一致，用各家立绘拼接、中间「胜负」的效果，加载久就停在这里，加载完再进牌桌；③回放时工具栏与宝牌指示器下房间类型一闪一闪；④工具栏细节参考《回放工具栏交互细节.mp4》，素材不对版。并要求加大核对力度，可拉 Codex 讨论、由 Claude 主导。

**分工与过程**
- Codex 调研（只读）：`build/paipu-reference/stage4/codex/report.md`。关键发现：4199 预制体 `Image.m_Sprite` 全为 0，原版在 `CImage.asset_path` 里按名赋图——工具栏底框确为 `4200/replaybox`，局卡 `chang_bg`，牌山／巡面板 `xun_list_bg`，巡项 `xun_item_bg`，展开耳 `expand_button(_bg)`，上下提示 `tip_arrow(_bg)`，分隔 `line1`，番种图 `3950/tile1–11`（繁中），代码框 `3951/inputbox`、问号 `3951/what`，滚动条 `4256/match_scroll_btn`；字体为 2891 fengyucumaokai（=`Lobby/Fonts/room-footer`）与 2893 haolong_0（=`Profile/Fonts/haolong_0`）。
- Codex 实现：数据层可用——`PaipuReplayer` 每局摘要（结算行、实际 delta、宝牌／里宝、牌面）、牌山代码、宿主每局随机盐（`engine.js` 两份逐字节一致，旧牌谱显示「此牌譜未記錄」）、Node／C# 对照与测试、弹框开合淡入淡出与跨弹框一击切换、惯性滚动。但它把界面全部改成自绘色块和默认字体、番种改文字，明确拒用 APK 原图（违背用户「素材已授权、从 APK 提取」），且 Unity 因许可／UPM 连接超时未能运行、无截图。Claude 保留其数据与交互，重写全部绘制层。

**Claude 的修改**
- 加载：回放入场改用进牌桌／预览共用的 `MatchIntroduction`（`Reenter(view, timeSource)`），立绘预热完即开始，加载未完时 `HoldAt(2.95)` 停在「勝負」，加载完、卡片滑出时（3.0 s）交给牌桌；退场改为观战同款 0.3 s 黑场淡出（`FinishReplayExit`）。删除小人围桌加载图。
- 闪烁：每步自动播放把下一帧挂在 `pendingReplayView`，下一次 Update 才应用；中间那一帧 `DrawReplay` 因 `pendingReplayView != null` 把 `GUI.enabled` 置 false，工具栏、名牌、「工具列／聽牌提示」、宝牌指示器下房间类型整体变灰。去掉该条件，并加审核计数（自动播放 10 秒内变灰重绘 0 次）。
- 底框「素材不对」的根因：`NativePanel.Slice` 用同一组 border 同时决定屏幕角尺寸和贴图 UV 切点，缩放不为 1 时角图被截短、斜角被拉进中段，金线成斜线、角形走样。新增 `ReplaySlice` 分开处理两者并按物理像素对齐。按参考实测：工具栏角按根缩放的 0.5 倍（1080 下 0.45），面板／局卡 1.0，巡项 0.65。
- 绘制层全部改回原版素材与字体，坐标按参考（2374×1080）实测：工具栏 1090×112、局板 104 宽、分隔线 76×0.9；局卡列 744 宽、标题带 70、每行 80、名字居中 x+295、分数右对齐 x+557、番种图 0.5 倍居中 x+615、类型色（自摸玫红／榮和红／放銃紫／荒牌流局灰蓝）取自参考；巡面板 276×610、项 227×70 间距 80；牌山面板 875×630、12 列 68 节距、牌 66×102 行距 112（只取牌面，裁掉 HandTexture 顶部牌背与底部透明边）、代码与盐用 SimHei（`Font/game`）。原版局列表只有一个面板级展开耳，审核改为 `replay-hand-expand`。
- 新素材 19 张（4200：line1、expand_button、tip_arrow、tip_arrow_bg、xun_item_bg；3951：inputbox、what；4256：match_scroll_btn；3950：`fan/tile1–11`），逐个按 Codex 清单核对 SHA-256，`source.json` 追加 bundle／apkEntry／pathId／size／border／sha256，新 `.meta` 与新 GUID。安装脚本 `build/paipu-reference/stage5/claude-install-replay-art.py`。
- 入场立绘：`MatchIntroduction` 每张卡取座位槽对应的 `I0` 姿势（部分皮肤在槽 1/2 用 `reverse-full`），而回放预热只含槽 0；卡在立绘到达前合成会一直空白。现预热 `I0` 槽 0–3。录屏中两张卡全白是录屏环境的预览模式把未下载角色当作已安装（`Installed` 直接取目录的 `available`）；录屏改设 `RespectPreviewAvailability=true`，与正式包一样按磁盘判断、缺包回退默认角色。审核夹具全座位是内置角色，没覆盖到这一点。
- 顺带修复：`CharacterPackService.ValidateInstalled` 在包目录已不在时删 `.ok` 抛 `DirectoryNotFoundException`，整条校验协程中断、后续角色包都不会就绪；同 `WardrobePackService` 处理方式忽略该 IO 异常。

**验证（Claude 实际运行）**
- `node --test --test-isolation=none tests/*.test.cjs`：273 通过；`node tests/check-paipu-replay.cjs`：12,370 座位帧、38 局摘要／牌山代码／盐 C#/Node 一致；Python 14 通过；两份 `engine.js` SHA-256 `3A2F5AAC…D61D` 一致。
- Roslyn（`build/paipu-reference/stage5/codex/check-roslyn.py`）：Runtime 151、Editor 86 退出 0。
- Unity 暂存工程 `PaipuReplayReview.Run` 16:9（1600×900）、20:9（1600×720）各 99 项通过（含勝負停留、0 帧变灰、弹框时图标亮度不变、跨弹框一击切换、盐缺值／有值、番种与结算、展开、上下箭头），网络请求 0、本机写入 0。
- 逐项并排对照（参考在上、我们按 1080 高换算在下）：`build/paipu-reference/stage6/cmp-*.png`（工具栏、局列表、巡列表、牌山首屏与尾部，16:9 与 20:9）。
- 编辑器今天多次在 UIElements／截图渲染内部原生崩溃（栈内无项目代码，12-08、12-09 也出现过），重跑通过；只结束 Claude 自己启动的 Unity 进程。
- Android 真机未测；未出 APK。

**仍不确定**：录像未演示展开耳展开后的样子（现为展开显示和牌牌面与宝牌／里宝）、问号点击内容（现为简短说明）、播放中开弹框是否暂停（沿用暂停）；盐为本项目宿主生成的随机串，非原版校验机制。