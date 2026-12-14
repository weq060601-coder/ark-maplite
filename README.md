# MapLite · 方舟地图清晰补丁

为《方舟：生存飞升》Steam Windows 64 位单机版制作的轻量地图补丁。利用本机 2K 底图，避免开关地图时反复调整整个场景的纹理设置，保留探索遮罩、玩家位置和标记。

**[下载 v1.1.0 公开测试版 · Windows x64 ZIP](https://github.com/weq060601-coder/ark-maplite/releases/download/v1.1.0/MapLite-v1.1.0-Windows-x64.zip)**　[版本说明与 SHA-256](https://github.com/weq060601-coder/ark-maplite/releases/tag/v1.1.0)

## 安装和卸载

1. 退出方舟，将 ZIP 完整解压到可写目录。
2. 双击 **一键安装.cmd**。如果没有自动找到游戏，选择含有 `ShooterGame` 的安装目录。
3. 安装完成后关掉窗口，以后从 Steam 正常启动。新增或移除 DLC 后，再运行一次安装脚本。

退出游戏后双击 **一键卸载.cmd** 即可卸载。也可以打开 `MapLite.exe` 查看状态、重新扫描或修复。

安装器离线运行，无需 Python、Node.js 或 UE4SS，无需常驻后台。它不会读取存档、启动游戏或下载 DLC。若检测到完整的旧版 ASAMapTexture 1.0、1.1 或 1.2，会将其移到游戏目录下的 `MapLite Backups`。卸载时保留备份，不会自动重新启用旧插件。详见[使用说明](使用说明.txt)。

## 支持范围

| 地图 | 验证情况 |
| --- | --- |
| 仙境 Ragnarok | 游戏 101.24（Steam Build 27347080）单机实测，包含复活选点界面 |
| 孤岛、焦土、灭绝、Dragontopia、创世纪 1 主地图 | 随本体提供的底图已通过离线生成与校验，尚未逐张进游戏测试 |
| 其他已安装的官方 DLC | 尝试识别同格式底图，跳过无法确认的资源。未下载的独立资源无法提前处理 |
| 畸变、创世纪 1 海洋层 | 保持原样 |

> 安装器未做代码签名。联机、反作弊环境和其他地图替换补丁的兼容性尚未验证。游戏更新后如出现异常，先卸载补丁。若提示资源不匹配，请勿强行安装。

## 构建与测试

在 Windows 64 位 PowerShell 运行 `.\Build.ps1`，使用 .NET Framework 自带的 C# 编译器。
默认使用预编译的 assets/scalar.wasm。需要重新编译解码器时，使用 Zig 0.13.0 运行 `.\RebuildDecoder.ps1 -Zig '完整的 zig.exe 路径'`。
运行 `.\Verify.exe` 测试需本机有一份 Steam 版方舟，测试目录与游戏处于同一 NTFS 卷，已安装仙境，游戏处于关闭状态。测试在单独的临时目录中用只读方式读取原包，通过硬链接避免复制大型文件。生成的 preview.png 含本机路径，不应分发。
运行 `.\Package.ps1` 生成玩家 ZIP。命令行模式为 MapLite.exe /install 和 MapLite.exe /remove。未找到唯一游戏时改为手动选择。

## 原理与边界

安装器在 Windows JSRT 的 WebAssembly 环境中解码本地指定分块，不执行来自游戏的脚本。基础五图和仙境使用固定 SHA-256 校验。Cook.cs 保留本机纹理层内容，只调整内嵌方式。基础底图更新后如校验失败则停止。
assets 下的 index5、index6、head5、head6 和 empty.pak 是由 retoc v0.1.5 生成的容器目录、头部和空包，chunks.txt 仅存包 ID 及校验值。无地图图像、游戏二进制、玩家配置或存档。
五图和六图使用不同索引，二者共用文件名 ShooterGame-MapLite-Windows_P。Dlc.cs 在每次安装或修复时扫描本机其他 pakchunk 数字分包，要求同包配置引用以及指定的 Texture2D 头、导入与 12 层 DXT1 布局，最多 24 张。未下载、其他包命名或非兼容底图不会自动得到支持。Index.cs 按实际内容写入容器目录、包头和 BLAKE3 校验值。无新增底图时需与 retoc 生成的基准文件逐字节匹配。额外组合的哈希记录保存在同名 .maplite 文件，供下次校验与卸载使用。
Setup.cs 只迁移已知哈希且目录内容匹配的 ASAMapTexture 插件，安装失败会尝试撤回目录移动和补丁改动。断电或进程被强制中止后请重新校验。验证工具用隔离目录中的模拟分包测试新底图，测试资源不随源码发布。仅仙境进行过实际游戏测试。

## 第三方组件

- vendor/ooz-source.zip 为 SnosMe/ooz-wasm 源码，提交 ebed82851988add824e092dc4db320c8fa39aaca，来自 https://github.com/SnosMe/ooz-wasm 。其中包括 Powzix 的 ooz 解码器。许可见 vendor/GPL-3.0.txt。
- assets/scalar.wasm 由上述源码与本项目 scalar 目录下的标量兼容实现构建，使用不同的输入输出缓冲区及受限内存分配。修改日期为 2026-12-14，解码组件遵循 GPL-3.0-or-later，包含完整构建源码。软件按原样提供，不作担保。
- 容器元数据制作工具 https://github.com/trumank/retoc ，许可见 vendor/retoc-LICENSE.txt。玩家无需下载该工具。
