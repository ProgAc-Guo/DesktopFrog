# 构建和运行

在 64 位 Windows 10 或 Windows 11 上，用 PowerShell 打开仓库目录。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\DesktopFrog.exe
```

命令中的 `-ExecutionPolicy Bypass` 只影响这次 PowerShell 进程。脚本使用系统 .NET Framework 自带的 C# 编译器，生成单个 `DesktopFrog.exe`，内置原版小蛙的动画帧、演示音乐和素材说明。

启动后确认小蛙闭眼，头顶的 `Z` 依次向上飘出并淡去。左键点记事本或浏览器窗口，确认黄色 `!` 出现后小蛙开始跳和播放音乐。停敲一秒后应暂停跳动和音乐，三秒后应重新睡着。再敲一下，歌曲应从刚才的位置续播。右键点「送走小跳蛙」退出程序。

`Frog.cs` 包含 WPF 窗口、Raw Input 键盘事件处理及 WPF `MediaPlayer` 播放逻辑。`sprites.png` 是透明动画帧图集，`frog-demo-v1.wav` 是演示音轨。
