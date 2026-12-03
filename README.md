# 桌面小跳蛙 · DesktopFrog

一个键盘驱动的 Windows 桌面宠物。启动后，最初那只浅绿色小蛙会出现在桌面右下角，闭着眼睛，头顶的 `Z` 一个接一个慢慢往外飘。左键点屏幕任意位置或敲键可以叫醒它。它会先冒出黄色 `!`，然后跳起来，音乐从暂停处接着播。

## 下载并使用

**[下载 DesktopFrog.exe（64 位 Windows）](https://github.com/ProgAc-Guo/DesktopFrog/releases/latest/download/DesktopFrog.exe)**

**[下载 DesktopFrog-macOS.zip（Apple 芯片和 Intel）](https://github.com/ProgAc-Guo/DesktopFrog/releases/latest/download/DesktopFrog-macOS.zip)**

- **Windows 10 或 11**：下载后双击 `DesktopFrog.exe` 即可启动。
- **macOS 12 或更新版本**：解压 ZIP，把 `DesktopFrog.app` 拖到「应用程序」后双击打开。要在其他应用里敲键时触发小蛙，请在「系统设置 → 隐私与安全性 → 输入监控」允许 DesktopFrog，再重新打开小蛙。[Apple 输入监控说明](https://support.apple.com/guide/mac-help/control-access-to-input-monitoring-on-mac-mchl4cedafb6/mac)

Mac 版未经过 Apple 公证。首次打开若被系统拦截，可信任此项目的用户可在「隐私与安全性」中选择「仍要打开」。[Apple 打开方式说明](https://support.apple.com/zh-cn/102445)

两个版本都内置最初那只浅绿色小蛙的动画和青蛙乐队的《小跳蛙》剪辑版，无需编译。左键拖动小蛙可以挪位置，右键点 **送走小跳蛙** 即可退出。

[查看发布记录](https://github.com/ProgAc-Guo/DesktopFrog/releases)

- 即使焦点在其他窗口，敲键也会让小蛙跳和唱。
- 停敲满一秒，小蛙停跳，音乐暂停。满三秒，小蛙闭眼睡觉。

## 从源码构建

以下步骤适用于 Windows。Mac 版构建见 [构建说明](BUILD.md)。

1. 在仓库页面点 **Code → Download ZIP**，解压到本机。
2. 在解压后的目录打开 PowerShell，运行下面的命令。

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
   ```

3. 双击生成的 `DesktopFrog.exe`。

需要 64 位 Windows 10 或 Windows 11，以及系统自带的 Windows PowerShell 和 .NET Framework 4.x。构建无需下载 NuGet 包。详细步骤见 [构建说明](BUILD.md)。

## 音乐和键盘输入

Release 下载包内置《小跳蛙》，从原曲 00:07.000 开始。从仓库源码直接构建时默认使用原创演示旋律。想在本机使用自己的歌曲，可以把有权使用的 MP3 命名为 `local-music.mp3`。Windows 将它放到 EXE 旁，Mac 放到 `~/Library/Application Support/DesktopFrog/`（目录可自行创建），再重启小蛙。有关素材范围，详见 [素材说明](ASSETS.md)。

Windows 版用 Raw Input 接收按键和鼠标左键事件。Mac 版用只读事件监听触发动画。两版都不保存或上传键盘、鼠标输入。

## 许可证

本仓库的代码和原创演示旋律采用 [MIT 许可证](LICENSE)。小蛙动画帧和图标的来源见 [素材说明](ASSETS.md)。

[贡献指南](CONTRIBUTING.md) · [GitHub 上传步骤](PUBLISH.md)
