# 0.6.54 源码与安装包发布交接

时间：2026-12-12（东京时间）。用户在手机测试 0.6.54 后明确指示「测过了，发布吧」，授权提交并推送 main、创建 GitHub Release 附 APK。

目标：Release `unity-0.6.54`（测试版标记）；main 基线 `8b13658a`（0.6.45 发布记录）。只发布 0.6.54 APK，不发布中间 0.6.46–0.6.53 测试包。

## 范围

源码提交包含 0.6.46–0.6.54 各轮（R16 UI 反馈、R17 原版装扮样式、最近对战玩家与友人转场、观战、宿舍与资料卡小修、手机反馈七项、动态皮肤进场 R1–R3、终局首位 celebrate R4、真机进场修复与换装预览 R5、皮肤加载缓存与双指缩放 R6、Saber v2 目录、牌谱页与对局回放两轮）的源码、必要资源与 `.meta`、资源目录、测试、构建／校验脚本、交接与 `docs/reference`，以及 0.6.46–0.6.54 的 SHA 文本。

预览只纳入体积较小的最终目录：`2026-11-26-ui-feedback-r16`、`2026-11-27-right-style-r17`、`2026-12-04-dorm-fixes`、`2026-12-04-seven-fixes`、`2026-12-08-saber-part2`、`2026-12-09-paipu-replay`。其余预览（最近对战约 61 MB、观战约 110 MB、动态皮肤各轮 1–5 GB）和历史 SHA、旧 APK 的本机删除、build／tools 缓存、密钥、玩家数据均不纳入，留在本机工作区。

## APK

`dist/yunjian-riichi-unity-0.6.54.apk`，0.6.54 / 102，371697218 字节，SHA-256 `16262e205a805ba04c35be6cd4a771885f3863589a7b120da30f2c2071b1b600`。v1/v2、独立 v1、原证书、16 KB 对齐通过；13 组实际包内容检查通过（含新 `scripts/verify-paipu-apk.py` 18 项）。构建入口 `scripts/build-paipu-0654.ps1`。

验证：Node 273、Python 14（构建前运行）；用户已在手机上测试本包并要求发布。双机牌谱同步等细项以用户反馈为准。

## 发布完成

- 源码提交 [`2b7f3935`](https://github.com/Rtyu3221cc/YunJianRiiChi/commit/2b7f3935400cb482f1045f7ce1c9c2e7e731821e)，445 个显式清单文件（`git add --pathspec-from-file`），已推送 main。标签 `unity-0.6.54` 指向此提交；随后只追加本记录的文档提交。
- [Release unity-0.6.54](https://github.com/Rtyu3221cc/YunJianRiiChi/releases/tag/unity-0.6.54)：测试版、未设 latest，附件 `yunjian-riichi-unity-0.6.54.apk`。GitHub 返回 371697218 字节、状态 uploaded、digest `sha256:16262e20…b600` 与本地一致；`git ls-remote` 核对远端 main 与标签。说明正文首次上传带 UTF-8 BOM，已用无 BOM 文本重新编辑。未重新下载附件。
- 没有重发角色／进场附件／装扮资源包，也没有修改公开目录的 URL 或摘要。
