# 构建和运行

## Windows

在 64 位 Windows 10 或 Windows 11 上，用 PowerShell 打开仓库目录。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\DesktopFrog.exe
```

命令中的 `-ExecutionPolicy Bypass` 只影响这次 PowerShell 进程。脚本使用系统 .NET Framework 自带的 C# 编译器，生成单个 `DesktopFrog.exe`，内置原版小蛙的动画帧、演示音乐和素材说明。

启动后确认小蛙闭眼，头顶的 `Z` 依次向上飘出并淡去。左键点记事本或浏览器窗口，确认黄色 `!` 出现后小蛙开始跳和播放音乐。停敲一秒后应暂停跳动和音乐，三秒后应重新睡着。再敲一下，歌曲应从刚才的位置续播。右键点「送走小跳蛙」退出程序。

`Frog.cs` 包含 WPF 窗口、Raw Input 键盘事件处理及 WPF `MediaPlayer` 播放逻辑。`sprites.png` 是透明动画帧图集，`frog-demo-v1.wav` 是演示音轨。

## macOS

在安装了 Xcode 或 Xcode 命令行工具的 Mac 上，在仓库目录执行以下命令。

```bash
bash macOS/build.sh
```

脚本生成 `dist/DesktopFrog-macOS.zip`，其中的 `DesktopFrog.app` 是 macOS 12 及以上可运行的通用应用，包含 Apple 芯片和 Intel 两种架构。脚本检查签名、两种架构和睡眠唤醒状态。需要在其他应用中响应键盘时，请在系统设置中开启输入监控。GitHub Actions 里的 **Build macOS app** 可以手动运行同一构建。

源码构建默认内置演示旋律。要打包有权分发的 MP3，Windows 构建可传入 `-MusicPath`，macOS 构建可设置 `FROG_MUSIC_PATH`。官方 Release 使用从第 7 秒开始的《小跳蛙》剪辑版。
