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
        private const string DefaultSong = "frog-demo-v1.wav";
        private const int SpriteWidth = 183;
        private const int SpriteHeight = 198;
        private const int SheetColumns = 6;

        private readonly Image frog = new Image();
        private readonly BitmapSource idle;
        private readonly BitmapSource[] frames = new BitmapSource[FrameCount];
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly DispatcherTimer animation = new DispatcherTimer(DispatcherPriority.Render);
        private KeyboardInput keyboard;
        private MediaPlayer music;
        private bool songReady;
        private bool hopping;
        private long lastKeyAt;
        private long animationStart;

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
            Content = frog;

            for (int index = 0; index < frames.Length; index++)
                frames[index] = ReadSprite(spriteSheet, index);

            animation.Interval = TimeSpan.FromMilliseconds(12);
            animation.Tick += (_, __) => UpdateAnimation();
            SourceInitialized += RegisterKeyboard;
            OpenDefaultMusic(musicDirectory);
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
                string path = Path.Combine(directory, DefaultSong);
                using (Stream song = typeof(FrogWindow).Assembly.GetManifestResourceStream(DefaultSong))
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

        private void RegisterKeyboard(object sender, EventArgs args)
        {
            try
            {
                var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
                keyboard = new KeyboardInput(source, OnKeystroke);
            }
            catch (Win32Exception error)
            {
                MessageBox.Show("无法接收键盘输入。\n" + error.Message, Title,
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
            if (hopping && now - lastKeyAt >= IdleAfterMilliseconds)
                Rest();

            lastKeyAt = now;
            if (hopping) return;

            hopping = true;
            animationStart = now;
            frog.Source = frames[FirstJumpFrame];
            if (songReady) music.Play();
            animation.Start();
        }

        private void UpdateAnimation()
        {
            long now = clock.ElapsedMilliseconds;
            if (now - lastKeyAt >= IdleAfterMilliseconds)
            {
                Rest();
                return;
            }

            int frame = (int)(((now - animationStart) * FramesPerSecond / 1000 + FirstJumpFrame) % FrameCount);
            frog.Source = frames[frame];
        }

        private void Rest()
        {
            animation.Stop();
            hopping = false;
            frog.Source = idle;
            if (songReady) music.Pause();
        }

        private void OpenMusic(string path)
        {
            music = new MediaPlayer();
            music.MediaOpened += (_, __) =>
            {
                songReady = true;
                if (hopping) music.Play();
            };
            music.MediaEnded += (_, __) =>
            {
                music.Position = TimeSpan.Zero;
                if (hopping) music.Play();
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
            if (keyboard != null) keyboard.Dispose();
            if (music != null) music.Close();
            base.OnClosed(args);
        }
    }

    internal sealed class KeyboardInput : IDisposable
    {
        private const int InputMessage = 0x00FF;
        private const int DeviceChangeMessage = 0x00FE;
        private const uint ReadInput = 0x10000003;
        private const uint KeyboardType = 1;
        private const uint ReceiveInBackground = 0x00000100;
        private const uint DeviceNotifications = 0x00002000;
        private const uint RemoveRegistration = 0x00000001;
        private const ushort KeyReleased = 1;
        private const ushort ExtendedKeyFlags = 6;

        private readonly HwndSource window;
        private readonly Action keyPressed;
        private readonly HashSet<Tuple<IntPtr, int>> heldKeys = new HashSet<Tuple<IntPtr, int>>();

        public KeyboardInput(HwndSource window, Action keyPressed)
        {
            this.window = window;
            this.keyPressed = keyPressed;
            if (!Register(ReceiveInBackground | DeviceNotifications, window.Handle))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            window.AddHook(HandleInput);
        }

        private static bool Register(uint flags, IntPtr target)
        {
            var device = new RawInputDevice { UsagePage = 1, Usage = 6, Flags = flags, Target = target };
            return RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf(typeof(RawInputDevice)));
        }

        private unsafe IntPtr HandleInput(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == DeviceChangeMessage && wParam.ToInt64() == 2)
                heldKeys.RemoveWhere(key => key.Item1 == lParam);

            if (message == InputMessage)
            {
                RawKeyboardInput input;
                uint size = (uint)sizeof(RawKeyboardInput);
                uint bytes = GetRawInputData(lParam, ReadInput, &input, ref size, (uint)sizeof(RawInputHeader));
                if (bytes == sizeof(RawKeyboardInput) && input.Header.Type == KeyboardType && input.VirtualKey != 0xFF)
                {
                    int scanCode = input.MakeCode == 0 ? 0x10000 | input.VirtualKey : input.MakeCode;
                    var key = Tuple.Create(input.Header.Device, (scanCode << 3) | (input.Flags & ExtendedKeyFlags));
                    if ((input.Flags & KeyReleased) != 0)
                        heldKeys.Remove(key);
                    else if (heldKeys.Add(key))
                        keyPressed();
                }
            }

            return IntPtr.Zero;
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
        private struct RawKeyboardInput
        {
            public RawInputHeader Header;
            public ushort MakeCode;
            public ushort Flags;
            public ushort Reserved;
            public ushort VirtualKey;
            public uint Message;
            public uint ExtraInformation;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(ref RawInputDevice devices, uint count, uint size);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern unsafe uint GetRawInputData(IntPtr input, uint command, RawKeyboardInput* data,
            ref uint size, uint headerSize);
    }
}
