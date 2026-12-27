# 第三方许可与源码获取

[返回首页](../README.md) · [MineKnock 4.0.0 发布页](https://github.com/akiyamakrina-tech/MineKnock/releases/tag/v4.0.0) · [公共节点与连接故障](PUBLIC_NODES.md)

## 你想下载哪一份？

| 用途 | 文件 |
| --- | --- |
| 和好友玩 Minecraft Java 版 | [MineKnock.exe，Windows x64](https://github.com/akiyamakrina-tech/MineKnock/releases/download/v4.0.0/MineKnock.exe) |
| 查看或修改 MineKnock | [MineKnock v4.0.0 源码](https://github.com/akiyamakrina-tech/MineKnock/tree/v4.0.0) · [下载 ZIP](https://github.com/akiyamakrina-tech/MineKnock/archive/refs/tags/v4.0.0.zip) |
| 获取 EXE 内两个 EasyTier 程序的对应源码 | [下载 EasyTier 同版源码包](https://github.com/akiyamakrina-tech/MineKnock/releases/download/v4.0.0/EasyTier-source-f7186de7.zip) · [查看上游固定提交](https://github.com/EasyTier/EasyTier/tree/f7186de73ef4fbd63f1c0b778fbd56919977058a) · [上游 ZIP 备用下载](https://github.com/EasyTier/EasyTier/archive/f7186de73ef4fbd63f1c0b778fbd56919977058a.zip) |

GitHub 自动生成的 `Source code (zip)` 和 `Source code (tar.gz)` 是 MineKnock 本身的源码。EasyTier 源码放在单独的 **EasyTier-source-f7186de7.zip** 附件中，获取和阅读它无需启动联机工具，也无需加入小队。

## 哪些部分适用哪种许可？

**MineKnock 自有部分**包括桌面界面、小队审批、成员管理和游戏发现等代码。适用[MineKnock 社区许可 1.0](../LICENSE)。在许可范围内可以非商业使用、学习、修改和免费分享。商用须另获书面授权，许可第四条列出的主体不在授权范围内。具体条件见许可原文。

**EasyTier** 负责底层组网。MineKnock 随附上游未修改的 `easytier-core.exe` 和 `easytier-cli.exe`，分别作为独立进程运行，通过命令行、标准输入输出及本机套接字与桌面程序交互。它们适用 [GNU LGPL 第 3 版](../licenses/EasyTier-LGPL-3.0.txt)，连同该许可引用的 [GNU GPL 第 3 版](../licenses/GPL-3.0.txt) 阅读。自有部分的非商业和特定主体限制不适用于 EasyTier。上游源码中附有其他许可的材料依各自声明处理。

- 上游为 [EasyTier/EasyTier](https://github.com/EasyTier/EasyTier)，构建版本为 `2.7.2-f7186de7-20261226`，Windows x86_64 Nightly。
- 对应提交为 [`f7186de73ef4fbd63f1c0b778fbd56919977058a`](https://github.com/EasyTier/EasyTier/tree/f7186de73ef4fbd63f1c0b778fbd56919977058a)，参见[该提交的许可原文](https://github.com/EasyTier/EasyTier/blob/f7186de73ef4fbd63f1c0b778fbd56919977058a/LICENSE)、[构建说明](https://github.com/EasyTier/EasyTier/blob/f7186de73ef4fbd63f1c0b778fbd56919977058a/README_CN.md)及[构建流程](https://github.com/EasyTier/EasyTier/tree/f7186de73ef4fbd63f1c0b778fbd56919977058a/.github/workflows)。
- 上游 Nightly 会更新。要查看本版所用的实现，请使用上表的固定版本。要重建 MineKnock，请看[构建与校验](BUILD.md)。其中 `-FromBundle` 会从已有成品读取两个上游程序，单独编译 EasyTier 需要使用上游的构建流程。
- 本版仅自动启动校验值匹配的组件。你可以按各自许可单独使用、修改和再发布 EasyTier。要让自己构建的桌面程序使用修改后的组件，需同步调整构建脚本、运行时校验值和对应声明。

## 如何核对文件？

下面的 SHA-256 仅对应本次发布的两个附件。GitHub 将来重新生成的上游 ZIP 可能采用不同的压缩方式，请同时核对提交号。

| Release 附件 | SHA-256 |
| --- | --- |
| `MineKnock.exe` | `6b0e94a411524cbb21001f69081235dfba5cb1f131ea8fef346130e73f9c6001` |
| `EasyTier-source-f7186de7.zip` | `f51c40f6884050908556322b3a0bb698e2c9f1044aadb5fd0a34af238714869c` |

在下载目录打开 PowerShell，按需运行对应的一行。校验值不一致时请暂停运行并重新核对下载来源。本版 EXE 未做 Authenticode 签名。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\MineKnock.exe
Get-FileHash -Algorithm SHA256 -LiteralPath .\EasyTier-source-f7186de7.zip
```

## 如何离线查看和转发？

打开 MineKnock，点「使用帮助 → 许可与源码 → 许可原文」，可直接阅读随包的四份文本。查看原文不会启动组网。点「复制源码页」可以获取源码页链接。

首次准备联网组件后，可以在 Windows 资源管理器中打开 `%LOCALAPPDATA%\RedstoneLink\engine`。其中有 `MineKnock-4-第三方说明.txt`、`LICENSE.txt`（EasyTier）、`GPL-3.0.txt` 和 `MineKnock-Community.txt`。也可以直接阅读仓库的[随包声明](../第三方说明.txt)。

给朋友分享时，推荐发送[发布页](https://github.com/akiyamakrina-tech/MineKnock/releases/tag/v4.0.0)。直接发送文件时，请保留许可和声明，并把同版 EasyTier 源码包一并交给接收人。自行提供下载时，请在下载旁保留清晰、可用的同版源码获取方式并遵守各组件的许可。不要转发本机身份资料、小队配置或邀请码截图。

软件许可不承诺第三方节点永久可用。请在联网前阅读[公共节点与连接故障](PUBLIC_NODES.md)和[联网及隐私说明](PRIVACY.md)。
