# 桌面小跳蛙 · DesktopFrog

一个键盘驱动的 Windows 桌面宠物。启动后，最初那只浅绿色小蛙会出现在桌面右下角，闭着眼睛，头顶的 `Z` 一个接一个慢慢往外飘。左键点屏幕任意位置或敲键可以叫醒它。它会先冒出黄色 `!`，然后跳起来，音乐从暂停处接着播。

## 下载并使用

**[下载 DesktopFrog.exe（64 位 Windows）](https://github.com/ProgAc-Guo/DesktopFrog/releases/latest/download/DesktopFrog.exe)**

下载后双击 `DesktopFrog.exe` 即可启动，无需安装或编译。内置最初那只浅绿色小蛙的动画和演示音乐。支持 64 位 Windows 10 和 Windows 11。左键拖动小蛙可以挪位置，右键点 **送走小跳蛙** 即可退出。

[查看发布记录](https://github.com/ProgAc-Guo/DesktopFrog/releases)

- 即使焦点在其他窗口，敲键也会让小蛙跳和唱。
- 停敲满一秒，小蛙停跳，音乐暂停。满三秒，小蛙闭眼睡觉。

## 从源码构建

1. 在仓库页面点 **Code → Download ZIP**，解压到本机。
2. 在解压后的目录打开 PowerShell，运行下面的命令。

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
   ```

3. 双击生成的 `DesktopFrog.exe`。

需要 64 位 Windows 10 或 Windows 11，以及系统自带的 Windows PowerShell 和 .NET Framework 4.x。构建无需下载 NuGet 包。详细步骤见 [构建说明](BUILD.md)。

## 音乐和键盘输入

开源版使用一段原创演示旋律。想在本机使用自己的歌曲，可以把有权使用的 MP3 命名为 `local-music.mp3`，放到 `DesktopFrog.exe` 旁边，再重启小蛙。有关素材范围，详见 [素材说明](ASSETS.md)。

程序用 Windows Raw Input 接收按键和鼠标左键事件，以便在其他窗口也能触发动画。按键标识只在内存里用于区分新按键和按住时的自动重复。程序不保存或上传键盘、鼠标输入。

## 许可证

本仓库的代码和原创演示旋律采用 [MIT 许可证](LICENSE)。小蛙动画帧和图标的来源见 [素材说明](ASSETS.md)。

[贡献指南](CONTRIBUTING.md) · [GitHub 上传步骤](PUBLISH.md)
