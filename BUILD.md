# 构建和运行

在 64 位 Windows 10 或 Windows 11 上，用 PowerShell 打开仓库目录。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\DesktopFrog.exe
```

命令中的 `-ExecutionPolicy Bypass` 只影响这次 PowerShell 进程。脚本使用系统 .NET Framework 自带的 C# 编译器，生成单个 `DesktopFrog.exe`，内置原版小蛙的动画帧、演示音乐和素材说明。

测试时先切到记事本或浏览器，再敲几下键盘。小蛙应在其他窗口获得焦点时开始跳跃并播放音乐。停敲一秒后确认画面和声音都停止，再敲一下，歌曲应从刚才的位置续播。右键菜单中只有「送走小跳蛙」，用于退出程序。

`Frog.cs` 包含 WPF 窗口、Raw Input 键盘事件处理及 WPF `MediaPlayer` 播放逻辑。`sprites.png` 是透明动画帧图集，`frog-demo-v1.wav` 是演示音轨。
