using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DesktopFrog
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool firstInstance;
            using (var instance = new Mutex(true, @"Local\DesktopFrog-65E9AAB6", out firstInstance))
            {
                if (firstInstance)
                    new Application().Run(new FrogWindow());
            }
        }
    }

    internal sealed class FrogWindow : Window
    {
        private const int FrameCount = 29;
        private const int FramesPerSecond = 30;
        private const int FirstJumpFrame = 4;
        private const int IdleAfterMilliseconds = 1000;
        private const int SleepAfterMilliseconds = 3000;
        private const int WakeAlertMilliseconds = 280;
        private const int SleepGlyphSpacingMilliseconds = 900;
        private const int SleepGlyphLifetimeMilliseconds = 3 * SleepGlyphSpacingMilliseconds;
        private const string DefaultSong = "frog-demo-v1.wav";
        private const string ReleaseSong = "frog-release-song-v1.mp3";
        private const int SpriteWidth = 183;
        private const int SpriteHeight = 198;
        private const int SheetColumns = 6;

        private readonly Image frog = new Image();
        private readonly BitmapSource idle;
        private readonly BitmapSource[] frames = new BitmapSource[FrameCount];
        private readonly Canvas eyelids = new Canvas { IsHitTestVisible = false };
        private readonly Canvas sleepMarker = new Canvas { IsHitTestVisible = false };
        private readonly Canvas[] sleepGlyphs = new Canvas[3];
        private readonly Canvas wakeMarker = new Canvas { IsHitTestVisible = false };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly DispatcherTimer animation = new DispatcherTimer(DispatcherPriority.Render);
        private DesktopInput input;
        private MediaPlayer music;
        private bool songReady;
        private FrogState state = FrogState.Sleeping;
        private long lastActivityAt;
        private long alertStart;
        private long animationStart;
        private long sleepStart;

        private enum FrogState { Sleeping, Waking, Hopping, Awake }

        public FrogWindow(string musicDirectory = null)
        {
            BitmapSource spriteSheet = LoadSpriteSheet();
            idle = ReadSprite(spriteSheet, FrameCount);
            musicDirectory = musicDirectory ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DesktopFrog");

            Title = "桌面小跳蛙";
            Width = idle.PixelWidth;
            Height = idle.PixelHeight;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            Left = SystemParameters.WorkArea.Right - Width - 24;
            Top = SystemParameters.WorkArea.Bottom - Height - 16;

            frog.Source = idle;
            frog.Stretch = Stretch.Fill;
            frog.MouseLeftButtonDown += MoveFrog;
            frog.ContextMenu = new ContextMenu();
            var exit = new MenuItem { Header = "送走小跳蛙" };
            exit.Click += (_, __) => Close();
            frog.ContextMenu.Items.Add(exit);
            Content = CreateFrogVisuals();

            for (int index = 0; index < frames.Length; index++)
                frames[index] = ReadSprite(spriteSheet, index);

            animation.Tick += (_, __) => UpdateAnimation();
            Loaded += (_, __) => StartSleeping(clock.ElapsedMilliseconds);
            SourceInitialized += RegisterInput;
            OpenDefaultMusic(musicDirectory);
        }

        private Grid CreateFrogVisuals()
        {
            var frogLayer = new Grid();
            frogLayer.Children.Add(frog);
            frogLayer.Children.Add(eyelids);
            frogLayer.Children.Add(sleepMarker);
            frogLayer.Children.Add(wakeMarker);

            // Give the eye overlay the same brush bounds as the full sprite.
            eyelids.Children.Add(new System.Windows.Shapes.Rectangle
            {
                Width = idle.PixelWidth,
                Height = idle.PixelHeight,
                Fill = Brushes.Transparent
            });
            eyelids.OpacityMask = new ImageBrush(idle) { Stretch = Stretch.Fill };
            AddEyelid(new Rect(24, 91, 30, 38), Color.FromRgb(159, 181, 89),
                "M 32,106 Q 37.5,114 44,106");
            AddEyelid(new Rect(72, 102, 43, 43), Color.FromRgb(161, 187, 86),
                "M 82,121 Q 92.5,134 103,121");

            const string sleepGlyph = "M 2,2 H 13 L 2,13 H 13";
            var sleepInk = new SolidColorBrush(Color.FromRgb(220, 229, 255));
            var sleepOutline = new SolidColorBrush(Color.FromRgb(70, 77, 110));
            for (int i = 0; i < sleepGlyphs.Length; i++)
            {
                var glyph = new Canvas { RenderTransform = new ScaleTransform() };
                AddShape(glyph, sleepGlyph, null, sleepOutline, 4.2);
                AddShape(glyph, sleepGlyph, null, sleepInk, 2.3);
                sleepGlyphs[i] = glyph;
                sleepMarker.Children.Add(glyph);
            }

            AddShape(wakeMarker, "M 85,45 Q 85,43 88,43 H 99 Q 102,43 102,46 L 99,69 Q 99,71 97,71 H 90 Q 88,71 88,69 Z " +
                "M 89,76 H 98 Q 100,76 100,78 V 85 Q 100,87 98,87 H 89 Q 87,87 87,85 V 78 Q 87,76 89,76 Z",
                new SolidColorBrush(Color.FromRgb(255, 207, 64)),
                new SolidColorBrush(Color.FromRgb(137, 87, 22)), 1.8);
            wakeMarker.Visibility = Visibility.Collapsed;
            return frogLayer;
        }

        private void AddEyelid(Rect bounds, Color color, string line)
        {
            var fill = new RadialGradientBrush();
            fill.GradientStops.Add(new GradientStop(color, 0.69));
            fill.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));
            var cover = new System.Windows.Shapes.Ellipse
            {
                Width = bounds.Width,
                Height = bounds.Height,
                Fill = fill
            };
            Canvas.SetLeft(cover, bounds.Left);
            Canvas.SetTop(cover, bounds.Top);
            eyelids.Children.Add(cover);
            AddShape(eyelids, line, null, new SolidColorBrush(Color.FromRgb(47, 66, 11)), 2.8);
        }

        private static void AddShape(Canvas layer, string geometry, Brush fill, Brush stroke, double thickness)
        {
            layer.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(geometry),
                Fill = fill,
                Stroke = stroke,
                StrokeThickness = thickness,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
        }

        private void OpenDefaultMusic(string directory)
        {
            try
            {
                string localSong = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "local-music.mp3");
                if (File.Exists(localSong))
                {
                    OpenMusic(localSong);
                    return;
                }

                Directory.CreateDirectory(directory);
                var assembly = typeof(FrogWindow).Assembly;
                string resource = assembly.GetManifestResourceInfo(ReleaseSong) == null ? DefaultSong : ReleaseSong;
                string path = Path.Combine(directory, resource);
                using (Stream song = assembly.GetManifestResourceStream(resource))
                {
                    // MediaPlayer opens a file URI, so unpack the embedded track on first use.
                    var cached = new FileInfo(path);
                    if (!cached.Exists || cached.Length != song.Length)
                    {
                        string staging = path + ".tmp";
                        using (FileStream file = File.Create(staging))
                            song.CopyTo(file);
                        if (cached.Exists) File.Replace(staging, path, null);
                        else File.Move(staging, path);
                    }
                }
                OpenMusic(path);
            }
            catch (IOException error) { ShowDefaultMusicError(error); }
            catch (UnauthorizedAccessException error) { ShowDefaultMusicError(error); }
        }

        private void ShowDefaultMusicError(Exception error)
        {
            Dispatcher.BeginInvoke(new Action(() => MessageBox.Show(this,
                "无法加载默认歌曲。\n" + error.Message, Title,
                MessageBoxButton.OK, MessageBoxImage.Warning)));
        }

        private static BitmapSource LoadSpriteSheet()
        {
            using (Stream stream = typeof(FrogWindow).Assembly.GetManifestResourceStream("sprites.png"))
            {
                var sprite = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat,
                    BitmapCacheOption.OnLoad);
                sprite.Freeze();
                return sprite;
            }
        }

        private static BitmapSource ReadSprite(BitmapSource sheet, int index)
        {
            var sprite = new CroppedBitmap(sheet, new Int32Rect(index % SheetColumns * SpriteWidth,
                index / SheetColumns * SpriteHeight, SpriteWidth, SpriteHeight));
            sprite.Freeze();
            return sprite;
        }

        private void RegisterInput(object sender, EventArgs args)
        {
            try
            {
                var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
                input = new DesktopInput(source, OnKeystroke, OnScreenClick);
            }
            catch (Win32Exception error)
            {
                MessageBox.Show("无法接收键盘或鼠标输入。\n" + error.Message, Title,
                    MessageBoxButton.OK, MessageBoxImage.Error);
                Dispatcher.BeginInvoke(new Action(Close));
            }
        }

        private void MoveFrog(object sender, MouseButtonEventArgs args)
        {
            if (args.LeftButton == MouseButtonState.Pressed)
                DragMove();
        }

        private void OnKeystroke()
        {
            long now = clock.ElapsedMilliseconds;
            UpdateState(now);
            lastActivityAt = now;
            if (state == FrogState.Sleeping)
                Wake(now);
            else if (state == FrogState.Awake)
                StartHopping(now);
        }

        private void OnScreenClick()
        {
            long now = clock.ElapsedMilliseconds;
            UpdateState(now);
            if (state != FrogState.Sleeping) return;

            lastActivityAt = now;
            Wake(now);
        }

        private void Wake(long now)
        {
            state = FrogState.Waking;
            alertStart = now;
            eyelids.Visibility = Visibility.Collapsed;
            sleepMarker.Visibility = Visibility.Collapsed;
            wakeMarker.Visibility = Visibility.Visible;
            animation.Interval = TimeSpan.FromMilliseconds(12);
        }

        private void StartSleeping(long now)
        {
            state = FrogState.Sleeping;
            sleepStart = now;
            eyelids.Visibility = Visibility.Visible;
            sleepMarker.Visibility = Visibility.Visible;
            UpdateSleepMarker(now);
            animation.Interval = TimeSpan.FromMilliseconds(33);
            animation.Start();
        }

        private void UpdateSleepMarker(long now)
        {
            for (int i = 0; i < sleepGlyphs.Length; i++)
            {
                Canvas glyph = sleepGlyphs[i];
                long age = now - sleepStart - i * SleepGlyphSpacingMilliseconds;
                if (age < 0)
                {
                    glyph.Visibility = Visibility.Collapsed;
                    continue;
                }

                double progress = (age % SleepGlyphLifetimeMilliseconds) / (double)SleepGlyphLifetimeMilliseconds;
                glyph.Visibility = Visibility.Visible;
                glyph.Opacity = Math.Min(1, Math.Min(progress / 0.12, (1 - progress) / 0.35));
                Canvas.SetLeft(glyph, 83 + 38 * progress);
                Canvas.SetTop(glyph, 78 - 50 * progress);
                var scale = (ScaleTransform)glyph.RenderTransform;
                scale.ScaleX = scale.ScaleY = 0.7 + 0.7 * progress;
            }
        }

        private void StartHopping(long now)
        {
            state = FrogState.Hopping;
            animationStart = now;
            wakeMarker.Visibility = Visibility.Collapsed;
            frog.Source = frames[FirstJumpFrame];
            if (songReady) music.Play();
        }

        private void UpdateAnimation()
        {
            long now = clock.ElapsedMilliseconds;
            if (state == FrogState.Sleeping)
            {
                UpdateSleepMarker(now);
                return;
            }

            UpdateState(now);
            if (state == FrogState.Hopping)
            {
                int frame = (int)(((now - animationStart) * FramesPerSecond / 1000 + FirstJumpFrame) % FrameCount);
                frog.Source = frames[frame];
            }
        }

        private void UpdateState(long now)
        {
            long idleFor = now - lastActivityAt;
            if (state == FrogState.Waking && now - alertStart >= WakeAlertMilliseconds && idleFor < IdleAfterMilliseconds)
                StartHopping(now);

            if ((state == FrogState.Hopping || state == FrogState.Waking) && idleFor >= IdleAfterMilliseconds)
            {
                state = FrogState.Awake;
                frog.Source = idle;
                wakeMarker.Visibility = Visibility.Collapsed;
                if (songReady) music.Pause();
            }

            if (state == FrogState.Awake && idleFor >= SleepAfterMilliseconds)
                StartSleeping(now);
        }

        private void OpenMusic(string path)
        {
            music = new MediaPlayer();
            music.MediaOpened += (_, __) =>
            {
                songReady = true;
                if (state == FrogState.Hopping) music.Play();
            };
            music.MediaEnded += (_, __) =>
            {
                music.Position = TimeSpan.Zero;
                if (state == FrogState.Hopping) music.Play();
                else music.Pause();
            };
            music.MediaFailed += (_, args) =>
            {
                songReady = false;
                ShowDefaultMusicError(args.ErrorException);
            };
            music.Open(new Uri(path, UriKind.Absolute));
        }

        protected override void OnClosed(EventArgs args)
        {
            animation.Stop();
            if (input != null) input.Dispose();
            if (music != null) music.Close();
            base.OnClosed(args);
        }
    }

    internal sealed class DesktopInput : IDisposable
    {
        private const int InputMessage = 0x00FF;
        private const int DeviceChangeMessage = 0x00FE;
        private const uint ReadInput = 0x10000003;
        private const uint MouseType = 0;
        private const uint KeyboardType = 1;
        private const uint ReceiveInBackground = 0x00000100;
        private const uint DeviceNotifications = 0x00002000;
        private const uint RemoveRegistration = 0x00000001;
        private const ushort KeyReleased = 1;
        private const ushort ExtendedKeyFlags = 6;
        private const ushort LeftButtonDown = 1;

        private readonly HwndSource window;
        private readonly Action keyPressed;
        private readonly Action screenClicked;
        private readonly HashSet<Tuple<IntPtr, int>> heldKeys = new HashSet<Tuple<IntPtr, int>>();

        public DesktopInput(HwndSource window, Action keyPressed, Action screenClicked)
        {
            this.window = window;
            this.keyPressed = keyPressed;
            this.screenClicked = screenClicked;
            if (!Register(ReceiveInBackground | DeviceNotifications, window.Handle))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            window.AddHook(HandleInput);
        }

        private static bool Register(uint flags, IntPtr target)
        {
            var devices = new[]
            {
                new RawInputDevice { UsagePage = 1, Usage = 6, Flags = flags, Target = target },
                new RawInputDevice { UsagePage = 1, Usage = 2, Flags = flags, Target = target }
            };
            return RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf(typeof(RawInputDevice)));
        }

        private unsafe IntPtr HandleInput(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == DeviceChangeMessage && wParam.ToInt64() == 2)
                heldKeys.RemoveWhere(key => key.Item1 == lParam);

            if (message == InputMessage)
            {
                RawInputPacket packet;
                uint size = (uint)sizeof(RawInputPacket);
                uint headerSize = (uint)sizeof(RawInputHeader);
                uint bytes = GetRawInputData(lParam, ReadInput, &packet, ref size, headerSize);
                if (bytes == headerSize + sizeof(RawKeyboard) && packet.Header.Type == KeyboardType)
                    HandleKey(packet.Header.Device, packet.Data.Keyboard);
                else if (bytes == headerSize + sizeof(RawMouse) && packet.Header.Type == MouseType &&
                    (packet.Data.Mouse.ButtonFlags & LeftButtonDown) != 0)
                    screenClicked();
            }

            return IntPtr.Zero;
        }

        private void HandleKey(IntPtr device, RawKeyboard input)
        {
            if (input.VirtualKey == 0xFF) return;

            int scanCode = input.MakeCode == 0 ? 0x10000 | input.VirtualKey : input.MakeCode;
            var key = Tuple.Create(device, (scanCode << 3) | (input.Flags & ExtendedKeyFlags));
            if ((input.Flags & KeyReleased) != 0)
                heldKeys.Remove(key);
            else if (heldKeys.Add(key))
                keyPressed();
        }

        public void Dispose()
        {
            window.RemoveHook(HandleInput);
            Register(RemoveRegistration, IntPtr.Zero);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawInputDevice
        {
            public ushort UsagePage;
            public ushort Usage;
            public uint Flags;
            public IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawInputHeader
        {
            public uint Type;
            public uint Size;
            public IntPtr Device;
            public IntPtr Parameter;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawInputPacket
        {
            public RawInputHeader Header;
            public RawInputPayload Data;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct RawInputPayload
        {
            [FieldOffset(0)] public RawKeyboard Keyboard;
            [FieldOffset(0)] public RawMouse Mouse;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct RawMouse
        {
            [FieldOffset(4)] public ushort ButtonFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawKeyboard
        {
            public ushort MakeCode;
            public ushort Flags;
            public ushort Reserved;
            public ushort VirtualKey;
            public uint Message;
            public uint ExtraInformation;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices([In] RawInputDevice[] devices, uint count, uint size);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern unsafe uint GetRawInputData(IntPtr input, uint command, RawInputPacket* data,
            ref uint size, uint headerSize);
    }
}
