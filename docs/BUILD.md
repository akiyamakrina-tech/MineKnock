# 构建与校验

[返回首页](../README.md) · [第三方许可与源码获取](THIRD_PARTY.md) · [验证范围](TESTS.md)

[发布页](https://github.com/akiyamakrina-tech/MineKnock/releases/tag/v4.0.0)的 `MineKnock.exe` 可用于下文的 `-FromBundle`。单独提供的 `EasyTier-source-f7186de7.zip` 是上游源码归档，供阅读和按上游流程构建。此处 `-Archive` 参数只接受固定摘要的 **Windows 二进制归档**。

在 Windows x64 使用 PowerShell 7.4 或更高版本、.NET Framework 4.8/4.8.1、WPF 和系统自带的 .NET Framework C# 编译器。此次测试环境为 PowerShell 7.6.9、随附 Roslyn 5.0、.NET Framework 4.8.1。无需管理员权限或额外常驻服务。

## 从固定上游构建

在仓库根目录打开 PowerShell 7。准备 [EasyTier 官方构建](https://github.com/EasyTier/EasyTier/releases/tag/nightly) 的 Windows x86_64 归档。使用 2.7.2-f7186de7-20261226 以避免另一构建启动时对 Packet.dll 的依赖。`-Fetch` 会访问上游，默认不联网下载。构建脚本核对归档和两个程序的 SHA-256，不会接受同名不同内容的构建。

```powershell
./tools/build.ps1 -Archive ./.deps/easytier-windows.zip
```

也可在没有缓存时尝试 `./tools/build.ps1 -Fetch`。Nightly 链接是滚动链接，请勿为了通过校验直接修改摘要。原始文件摘要和同版源码获取方式见[第三方说明](../第三方说明.txt)。

## 从现有成品重建

如果上游更新了 Nightly，可以只读解析现有 EXE 的两个内嵌组件。解析器按名称、长度和固定 SHA-256 逐个验证，不执行输入的 EXE。桌面主程序与图标从源码重新编译，声明文件从当前工作树读取。

```powershell
./tools/build.ps1 -FromBundle ./MineKnock.exe -Output ./rebuilt
Get-FileHash -Algorithm SHA256 -LiteralPath ./rebuilt/MineKnock.exe
```

主程序用固定顺序、相对文件名、确定性编译、固定入口与清单构建，不写 PDB。图标由 WPF 根据 `src/Art.cs` 和 `tools/IconWriter.cs` 生成。相同工具链、同源、同版输入在本机不同目录重建应产生相同 EXE 摘要。系统 WPF、压缩库、字体及编译器差异可能影响跨机器复现结果。校验文件为 `SHA256SUMS.txt`。校验和不能代替可信分发渠道或发布者数字签名。此构建未做 Authenticode 签名。

## 依赖和分发

发行包只含一个主 EXE，启动联网组件时自动释放两个独立的上游应用和四份文本。其原始二进制只由 SHA-256、大小和来源固定，不进入 Git。修改独立组件后，可在你自己的构建中同步调整 `tools/build.ps1`、`src/Binaries.cs`、测试固定值及相应说明，遵守上游再分发条件。上游组件的 GNU LGPL 和 GPL 正文保留在 `licenses/` 和成品中。自有代码的非商业及特定主体条款不限制这些组件。

## 上传前检查

运行 `python -B tools/audit.py --exe ./dist/MineKnock.exe` 检查暂存区，提交后增加 `--head` 核对已提交内容与提交者邮箱。脚本输出文件名与问题类别，不输出命中的敏感内容。检查不能覆盖任意格式的秘密，也不能替代人工审阅。测试目录、运行配置、代码签名材料、本机路径和打包输出均不应进入 Git。
