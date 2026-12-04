using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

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
        private const int SpriteWidth = 183;
        private const int SpriteHeight = 198;
        private const int SheetColumns = 6;
        private const string SkinSettingsKey = @"HKEY_CURRENT_USER\Software\DesktopFrog";
        private const int LaughFrameCount = 415;
        private const int LaughSheetColumns = 10;
        private const int LaughClickCount = 5;
        private const int LaughClickGapMilliseconds = 700;
        private const int WakeSoundCount = 4;

        private readonly Image frog = new Image();
        private readonly BitmapSource idle;
        private readonly BitmapSource[] frames = new BitmapSource[FrameCount];
        private readonly BitmapSource yellowIdle;
        private readonly BitmapSource[] yellowFrames = new BitmapSource[FrameCount];
        private readonly GuitarSkin guitar = new GuitarSkin();
        private readonly Rect[] guitarFrameBounds = new Rect[FrameCount + 1];
        private readonly MenuItem classicSkin = new MenuItem { Header = "原版小跳蛙", IsCheckable = true };
        private readonly MenuItem guitarSkin = new MenuItem { Header = "吉他小跳蛙", IsCheckable = true };
        private readonly MenuItem yellowSkin = new MenuItem { Header = "黄色小跳蛙", IsCheckable = true };
        private readonly Canvas eyelids = new Canvas { IsHitTestVisible = false };
        private readonly Canvas greenEyelids = new Canvas();
        private readonly Canvas yellowEyelids = new Canvas();
        private readonly Canvas sleepMarker = new Canvas { IsHitTestVisible = false };
        private readonly Canvas[] sleepGlyphs = new Canvas[3];
        private readonly Canvas wakeMarker = new Canvas { IsHitTestVisible = false };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly DispatcherTimer animation = new DispatcherTimer(DispatcherPriority.Render);
        private DesktopInput input;
        private FrogState state = FrogState.Sleeping;
        private long lastActivityAt;
        private long alertStart;
        private long animationStart;
        private long sleepStart;
        private int currentFrame = FrameCount;
        private Skin selectedSkin;
        private Point? yellowPress;
        private bool yellowPressOnBody;
        private int yellowClicks;
        private long lastYellowClickAt;
        private BitmapSource laughSheet;
        private readonly BitmapSource[] laughFrames = new BitmapSource[LaughFrameCount];
        private Stream laughAudioStream;
        private SoundPlayer laughAudio;
        private int currentLaughFrame;
        private int previousWakeSound = -1;
        private readonly SoundPlayer[] wakeSounds = new SoundPlayer[WakeSoundCount];
        private SoundPlayer activeWakeSound;

        private enum FrogState { Sleeping, Waking, Hopping, Awake, Laughing }
        private enum Skin { Classic, Guitar, Yellow }

        public FrogWindow()
        {
            BitmapSource spriteSheet = LoadSpriteSheet("sprites.png");
            BitmapSource yellowSheet = LoadSpriteSheet("yellow-sprites.png");
            idle = ReadSprite(spriteSheet, FrameCount);
            yellowIdle = ReadSprite(yellowSheet, FrameCount);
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
            frog.MouseLeftButtonDown += OnFrogPressed;
            frog.MouseMove += OnFrogPointerMoved;
            frog.MouseLeftButtonUp += OnFrogReleased;
            frog.LostMouseCapture += (_, __) => yellowPress = null;
            frog.MouseRightButtonDown += (_, __) => yellowClicks = 0;
            frog.ContextMenu = CreateContextMenu();
            Content = CreateFrogVisuals();

            for (int index = 0; index < frames.Length; index++)
            {
                frames[index] = ReadSprite(spriteSheet, index);
                yellowFrames[index] = ReadSprite(yellowSheet, index);
                guitarFrameBounds[index] = GuitarSkin.GetBodyBounds(frames[index]);
            }

            guitarFrameBounds[FrameCount] = GuitarSkin.GetBodyBounds(idle);
            SelectSkin(LoadSkinPreference());

            animation.Tick += (_, __) => UpdateAnimation();
            Loaded += (_, __) => StartSleeping(clock.ElapsedMilliseconds);
            SourceInitialized += RegisterInput;
        }

        private ContextMenu CreateContextMenu()
        {
            var menu = new ContextMenu();
            var skins = new MenuItem { Header = "皮肤" };
            skins.Items.Add(classicSkin);
            skins.Items.Add(guitarSkin);
            skins.Items.Add(yellowSkin);
            classicSkin.Click += (_, __) => ChangeSkin(Skin.Classic);
            guitarSkin.Click += (_, __) => ChangeSkin(Skin.Guitar);
            yellowSkin.Click += (_, __) => ChangeSkin(Skin.Yellow);
            menu.Items.Add(skins);
            menu.Items.Add(new Separator());

            var exit = new MenuItem { Header = "送走小跳蛙" };
            exit.Click += (_, __) => Close();
            menu.Items.Add(exit);
            return menu;
        }

        private static Skin LoadSkinPreference()
        {
            try
            {
                switch (Registry.GetValue(SkinSettingsKey, "Skin", null) as string)
                {
                    case "guitar": return Skin.Guitar;
                    case "yellow": return Skin.Yellow;
                    default: return Skin.Classic;
                }
            }
            catch (Exception error)
            {
                if (!(error is IOException || error is UnauthorizedAccessException || error is SecurityException))
                    throw;
                return Skin.Classic;
            }
        }

        private void ChangeSkin(Skin skin)
        {
            SelectSkin(skin);
            try
            {
                Registry.SetValue(SkinSettingsKey, "Skin", skin.ToString().ToLowerInvariant());
            }
            catch (Exception error)
            {
                if (!(error is IOException || error is UnauthorizedAccessException || error is SecurityException))
                    throw;
                // The selected skin still works for this session.
            }
        }

        private void SelectSkin(Skin skin)
        {
            bool skinChanged = selectedSkin != skin;
            selectedSkin = skin;
            classicSkin.IsChecked = skin == Skin.Classic;
            guitarSkin.IsChecked = skin == Skin.Guitar;
            yellowSkin.IsChecked = skin == Skin.Yellow;
            guitar.Visibility = skin == Skin.Guitar ? Visibility.Visible : Visibility.Collapsed;
            greenEyelids.Visibility = skin == Skin.Yellow ? Visibility.Collapsed : Visibility.Visible;
            yellowEyelids.Visibility = skin == Skin.Yellow ? Visibility.Visible : Visibility.Collapsed;
            if (skinChanged)
            {
                yellowClicks = 0;
                StopWakeSound();
            }
            long now = clock.ElapsedMilliseconds;
            if (state == FrogState.Laughing)
            {
                if (skinChanged)
                    EndLaugh(now);
                return;
            }
            ShowFrame(currentFrame, now);
        }

        private Grid CreateFrogVisuals()
        {
            var frogLayer = new Grid();
            frogLayer.Children.Add(frog);
            frogLayer.Children.Add(eyelids);
            frogLayer.Children.Add(guitar);
            frogLayer.Children.Add(sleepMarker);
            frogLayer.Children.Add(wakeMarker);

            eyelids.Children.Add(greenEyelids);
            eyelids.Children.Add(yellowEyelids);
            SetEyelidMask(greenEyelids, idle);
            SetEyelidMask(yellowEyelids, yellowIdle);
            Color greenInk = Color.FromRgb(47, 66, 11);
            AddEyelid(greenEyelids, new Rect(24, 91, 30, 38), Color.FromRgb(159, 181, 89),
                "M 32,106 Q 37.5,114 44,106", greenInk);
            AddEyelid(greenEyelids, new Rect(72, 102, 43, 43), Color.FromRgb(161, 187, 86),
                "M 82,121 Q 92.5,134 103,121", greenInk);
            Color yellowInk = Color.FromRgb(102, 77, 22);
            AddEyelid(yellowEyelids, new Rect(23, 92, 30, 37), Color.FromRgb(214, 184, 76),
                "M 33,107 Q 38,114 43,106", yellowInk);
            AddEyelid(yellowEyelids, new Rect(71, 103, 43, 43), Color.FromRgb(224, 193, 76),
                "M 82,123 Q 92.5,134 103,122", yellowInk);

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

        private static void SetEyelidMask(Canvas layer, BitmapSource sprite)
        {
            layer.Width = sprite.PixelWidth;
            layer.Height = sprite.PixelHeight;
            // Give the brush the bounds of the entire sprite, including its transparent area.
            layer.Children.Add(new System.Windows.Shapes.Rectangle
            {
                Width = sprite.PixelWidth,
                Height = sprite.PixelHeight,
                Fill = Brushes.Transparent
            });
            layer.OpacityMask = new ImageBrush(sprite) { Stretch = Stretch.Fill };
        }

        private static void AddEyelid(Canvas layer, Rect bounds, Color color, string line, Color ink)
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
            layer.Children.Add(cover);
            AddShape(layer, line, null, new SolidColorBrush(ink), 2.8);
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

        private static BitmapSource LoadSpriteSheet(string resourceName)
        {
            using (Stream stream = typeof(FrogWindow).Assembly.GetManifestResourceStream(resourceName))
            {
                var sprite = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat,
                    BitmapCacheOption.OnLoad);
                sprite.Freeze();
                return sprite;
            }
        }

        private static BitmapSource ReadSprite(BitmapSource sheet, int index, int columns = SheetColumns)
        {
            var sprite = new CroppedBitmap(sheet, new Int32Rect(index % columns * SpriteWidth,
                index / columns * SpriteHeight, SpriteWidth, SpriteHeight));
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

        private void OnFrogPressed(object sender, MouseButtonEventArgs args)
        {
            if (args.LeftButton != MouseButtonState.Pressed)
                return;
            if (selectedSkin != Skin.Yellow || state == FrogState.Laughing)
            {
                DragMove();
                return;
            }

            Point position = args.GetPosition(frog);
            if (frog.CaptureMouse())
            {
                yellowPress = position;
                yellowPressOnBody = IsYellowFrogAt(position);
                args.Handled = true;
            }
        }

        private void OnFrogPointerMoved(object sender, MouseEventArgs args)
        {
            if (!yellowPress.HasValue || args.LeftButton != MouseButtonState.Pressed)
                return;

            Vector distance = args.GetPosition(frog) - yellowPress.Value;
            if (Math.Abs(distance.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(distance.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;

            yellowClicks = 0;
            yellowPress = null;
            frog.ReleaseMouseCapture();
            DragMove();
        }

        private void OnFrogReleased(object sender, MouseButtonEventArgs args)
        {
            if (!yellowPress.HasValue)
                return;

            yellowPress = null;
            frog.ReleaseMouseCapture();
            if (yellowPressOnBody)
                RegisterYellowClick(clock.ElapsedMilliseconds);
            else
                yellowClicks = 0;
            args.Handled = true;
        }

        private bool IsYellowFrogAt(Point position)
        {
            if (position.X < 0 || position.Y < 0 || position.X >= frog.ActualWidth || position.Y >= frog.ActualHeight)
                return false;

            var sprite = (BitmapSource)frog.Source;
            int x = (int)(position.X * sprite.PixelWidth / frog.ActualWidth);
            int y = (int)(position.Y * sprite.PixelHeight / frog.ActualHeight);
            if (sprite.Format != PixelFormats.Bgra32 && sprite.Format != PixelFormats.Pbgra32)
                sprite = new FormatConvertedBitmap(sprite, PixelFormats.Bgra32, null, 0);
            var pixel = new byte[4];
            sprite.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
            return pixel[3] >= 96;
        }

        private void RegisterYellowClick(long now)
        {
            if (selectedSkin != Skin.Yellow || state == FrogState.Laughing)
                return;

            HoldYellowPose(now);
            yellowClicks++;
            lastYellowClickAt = now;
            if (yellowClicks == LaughClickCount)
                StartLaugh();
            else if (state == FrogState.Sleeping)
            {
                lastActivityAt = now;
                Wake(now);
            }
        }

        private bool HoldYellowPose(long now)
        {
            if (now - lastYellowClickAt > LaughClickGapMilliseconds)
                yellowClicks = 0;
            return yellowClicks != 0;
        }

        private void StartLaugh()
        {
            yellowClicks = 0;
            if (laughSheet == null)
                laughSheet = LoadSpriteSheet("laugh-sprites.png");
            if (laughAudio == null)
            {
                laughAudioStream = typeof(FrogWindow).Assembly.GetManifestResourceStream("laugh-audio.wav");
                laughAudio = new SoundPlayer(laughAudioStream);
                laughAudio.Load();
            }

            state = FrogState.Laughing;
            eyelids.Visibility = Visibility.Collapsed;
            sleepMarker.Visibility = Visibility.Collapsed;
            wakeMarker.Visibility = Visibility.Collapsed;
            currentLaughFrame = -1;
            ShowLaughFrame(0);
            StopWakeSound();
            laughAudio.Play();
            animationStart = clock.ElapsedMilliseconds;
            animation.Interval = TimeSpan.FromMilliseconds(12);
            animation.Start();
        }

        private void ShowLaughFrame(int index)
        {
            if (currentLaughFrame == index)
                return;
            if (laughFrames[index] == null)
                laughFrames[index] = ReadSprite(laughSheet, index, LaughSheetColumns);
            currentLaughFrame = index;
            frog.Source = laughFrames[index];
        }

        private void EndLaugh(long now)
        {
            laughAudio.Stop();
            lastActivityAt = now;
            state = FrogState.Awake;
            ShowFrame(FrameCount, now);
        }

        private void OnKeystroke()
        {
            if (state == FrogState.Laughing) return;
            long now = clock.ElapsedMilliseconds;
            UpdateState(now);
            lastActivityAt = now;
            if (state == FrogState.Sleeping)
                Wake(now);
            else if (state == FrogState.Awake && !HoldYellowPose(now))
                StartHopping(now);
        }

        private void OnScreenClick()
        {
            if (state == FrogState.Laughing) return;
            if (yellowClicks != 0 && !IsYellowFrogAt(Mouse.GetPosition(frog)))
                yellowClicks = 0;
            long now = clock.ElapsedMilliseconds;
            UpdateState(now);
            if (state != FrogState.Sleeping) return;

            lastActivityAt = now;
            Wake(now);
        }

        private void Wake(long now)
        {
            if (state != FrogState.Sleeping) return;
            state = FrogState.Waking;
            alertStart = now;
            eyelids.Visibility = Visibility.Collapsed;
            sleepMarker.Visibility = Visibility.Collapsed;
            wakeMarker.Visibility = Visibility.Visible;
            animation.Interval = TimeSpan.FromMilliseconds(12);
            if (selectedSkin == Skin.Yellow)
                PlayWakeSound();
        }

        private static int DrawWakeSoundIndex(int previous)
        {
            int choiceCount = previous < 0 ? WakeSoundCount : WakeSoundCount - 1;
            int limit = 256 - 256 % choiceCount;
            var sample = new byte[1];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                do { random.GetBytes(sample); } while (sample[0] >= limit);
            }
            int index = sample[0] % choiceCount;
            return previous >= 0 && index >= previous ? index + 1 : index;
        }

        private void PlayWakeSound()
        {
            previousWakeSound = DrawWakeSoundIndex(previousWakeSound);
            if (wakeSounds[previousWakeSound] == null)
            {
                string resourceName = "wake-" + (previousWakeSound + 1) + ".wav";
                Stream stream = typeof(FrogWindow).Assembly.GetManifestResourceStream(resourceName);
                wakeSounds[previousWakeSound] = new SoundPlayer(stream);
                wakeSounds[previousWakeSound].Load();
            }
            activeWakeSound = wakeSounds[previousWakeSound];
            activeWakeSound.Play();
        }

        private void StopWakeSound()
        {
            if (activeWakeSound == null) return;
            activeWakeSound.Stop();
            activeWakeSound = null;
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
            ShowFrame(FirstJumpFrame, now);
        }

        private void ShowFrame(int frame, long now)
        {
            currentFrame = frame;
            if (selectedSkin == Skin.Yellow)
                frog.Source = frame == FrameCount ? yellowIdle : yellowFrames[frame];
            else
                frog.Source = frame == FrameCount ? idle : frames[frame];
            if (guitar.Visibility == Visibility.Visible)
            {
                long playingFor = state == FrogState.Hopping ? now - animationStart : 0;
                guitar.SetPose(guitarFrameBounds[frame], playingFor);
            }
        }

        private void UpdateAnimation()
        {
            AdvanceAnimation(clock.ElapsedMilliseconds);
        }

        private void AdvanceAnimation(long now)
        {
            if (state == FrogState.Laughing)
            {
                int frame = (int)((now - animationStart) * FramesPerSecond / 1000);
                if (frame < LaughFrameCount)
                    ShowLaughFrame(frame);
                else
                    EndLaugh(now);
                return;
            }

            if (state == FrogState.Sleeping)
            {
                UpdateSleepMarker(now);
                return;
            }

            if (HoldYellowPose(now)) return;
            UpdateState(now);
            if (state == FrogState.Hopping)
            {
                int frame = (int)(((now - animationStart) * FramesPerSecond / 1000 + FirstJumpFrame) % FrameCount);
                ShowFrame(frame, now);
            }
        }

        private void UpdateState(long now)
        {
            if (HoldYellowPose(now)) return;
            long idleFor = now - lastActivityAt;
            if (state == FrogState.Waking && now - alertStart >= WakeAlertMilliseconds && idleFor < IdleAfterMilliseconds)
                StartHopping(now);

            if ((state == FrogState.Hopping || state == FrogState.Waking) && idleFor >= IdleAfterMilliseconds)
            {
                state = FrogState.Awake;
                ShowFrame(FrameCount, now);
                wakeMarker.Visibility = Visibility.Collapsed;
            }

            if (state == FrogState.Awake && idleFor >= SleepAfterMilliseconds)
                StartSleeping(now);
        }

        protected override void OnClosed(EventArgs args)
        {
            animation.Stop();
            StopWakeSound();
            foreach (SoundPlayer player in wakeSounds)
            {
                if (player == null) continue;
                Stream stream = player.Stream;
                player.Dispose();
                stream.Dispose();
            }
            if (state == FrogState.Laughing) laughAudio.Stop();
            if (laughAudio != null) laughAudio.Dispose();
            if (laughAudioStream != null) laughAudioStream.Dispose();
            if (input != null) input.Dispose();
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
