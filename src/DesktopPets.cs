using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace AincradDesktop
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool first;
            using (var instance = new Mutex(true, @"Local\AincradDesktopPets.194F2A", out first))
            {
                if (!first) return;
                var app = new Application { ShutdownMode = ShutdownMode.OnLastWindowClose };
                try
                {
                    var kirito = new PetWindow(true);
                    var asuna = new PetWindow(false);
                    Rect area = SystemParameters.WorkArea;
                    double height = Math.Min(280, Math.Min(area.Height * 0.75, area.Width * 0.62));
                    double rightCenter = area.Right - 10 - height * PetArt.Aspect / 2;
                    asuna.Place(height, rightCenter, area.Bottom, area);
                    kirito.Place(height, rightCenter - height * 0.60, area.Bottom, area);
                    var pair = new Companions(kirito, asuna);
                    kirito.Show();
                    asuna.Show();
                    pair.Start();
                    app.Exit += delegate { pair.Stop(); };
                    app.Run();
                }
                catch (Exception error)
                {
                    MessageBox.Show("桌宠启动失败。\n" + error.Message, "桐人和亚丝娜");
                }
            }
        }
    }

    internal enum PetCommand { Touch, Talk, Drop, Walk, Visit, Wave, Rest, StopWalking }

    internal sealed class PetWindow : Window
    {
        internal readonly bool Kirito;
        internal Action<PetWindow, PetCommand> Command;
        internal Action<string, bool> CustomSpeech;
        internal bool Roaming = true;
        internal bool VoiceEnabled { get; private set; }
        internal bool Held { get { return pressed; } }
        internal bool Busy { get { return pressed || menu.IsOpen || editingSpeech; } }
        internal double Center { get { return Left + Width / 2; } }
        internal double Feet { get { return Top + Height; } }
        internal string Partner { get { return Kirito ? "亚丝娜" : "桐人"; } }
        private readonly UserControl portrait = new UserControl();
        private readonly ContextMenu menu = new ContextMenu();
        private readonly MenuItem rest = new MenuItem();
        private readonly TextBlock text = new TextBlock();
        private readonly Popup bubble = new Popup();
        private readonly ParallaxPortrait model;
        private readonly string outfitFile;
        private readonly MenuItem wardrobeMenu=new MenuItem {Header="换装"};
        private Outfit outfit;
        private Pose? displayedPose;
        private bool pressed, dragging;
        private bool editingSpeech;
        private Point pointerStart, windowStart;

        internal PetWindow(bool kirito) : this(kirito, Wardrobe.Location(kirito)) {}

        internal PetWindow(bool kirito, string settingsFile)
        {
            Kirito = kirito;
            VoiceEnabled = true;
            outfitFile=settingsFile;
            string name = kirito ? "桐人" : "亚丝娜";
            Title = name + " · 桌宠";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            model=new ParallaxPortrait(kirito);
            outfit=Wardrobe.Read(outfitFile,kirito);
            model.Wear(outfit);
            model.Animate(Pose.Idle,kirito,0,0,0);
            portrait.Content=model;
            portrait.Background=Brushes.Transparent;
            portrait.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            portrait.VerticalContentAlignment=VerticalAlignment.Stretch;
            portrait.Cursor = Cursors.Hand;
            // All pose sheets register the soles at 987 on their 1000-unit canvas.
            SizeChanged += delegate { portrait.RenderTransform = new TranslateTransform(0, ActualHeight * .013); };
            AutomationProperties.SetName(portrait, name);
            Content = portrait;
            BuildBubble();
            BuildMenu();
            portrait.MouseLeftButtonDown += Press;
            portrait.MouseMove += MovePointer;
            portrait.MouseLeftButtonUp += Release;
            portrait.MouseLeave += delegate {model.Look(0,0);};
            portrait.LostMouseCapture += delegate { if (pressed) FinishPointer(false); };
            Closed += delegate { HideBubble(); AnimeVoice.Stop(Kirito); };
        }

        private void BuildBubble()
        {
            text.Foreground = new SolidColorBrush(Color.FromRgb(43, 37, 42));
            text.FontFamily = new FontFamily("Microsoft YaHei UI");
            text.FontSize = 14;
            text.TextWrapping = TextWrapping.Wrap;
            text.MaxWidth = 185;
            var panel = new Border {
                Background = new SolidColorBrush(Color.FromArgb(248, 255, 250, 243)),
                BorderBrush = new SolidColorBrush(Kirito ? Color.FromRgb(93,105,120) : Color.FromRgb(174,98,87)),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
                Padding = new Thickness(11,6,11,7), Child = text };
            bubble.Child = panel;
            bubble.AllowsTransparency = true;
            bubble.Focusable = false;
            bubble.IsHitTestVisible = false;
            bubble.PlacementTarget = this;
            bubble.Placement = PlacementMode.Custom;
            bubble.CustomPopupPlacementCallback = delegate(Size tip, Size pet, Point offset)
            {
                double x = (pet.Width - tip.Width) / 2;
                return new[] { new CustomPopupPlacement(new Point(x, -tip.Height - 2), PopupPrimaryAxis.Horizontal),
                    new CustomPopupPlacement(new Point(x, 8), PopupPrimaryAxis.Horizontal) };
            };
        }

        private void BuildMenu()
        {
            foreach(Outfit choice in Wardrobe.For(Kirito))
            {
                Outfit option=choice;
                var item=Item(option.Label,delegate {ChangeOutfit(option);});
                item.Tag=option;item.IsCheckable=true;item.IsChecked=option==outfit;
                wardrobeMenu.Items.Add(item);
            }
            menu.Items.Add(wardrobeMenu);
            var parallax=new MenuItem{Header="鼠标视差",IsCheckable=true,IsChecked=true};
            parallax.Click+=delegate {model.FollowPointer=parallax.IsChecked;};
            menu.Items.Add(parallax);
            var voice = new MenuItem { Header = "播放合成语音", IsCheckable = true, IsChecked = VoiceEnabled };
            voice.Click += delegate {
                VoiceEnabled = voice.IsChecked;
                if (!VoiceEnabled) AnimeVoice.Stop(Kirito);
            };
            menu.Items.Add(voice);
            menu.Items.Add(Item((Kirito ? "让桐人" : "让亚丝娜") + "念一句…", delegate { EnterSpeech(); }));
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("去找" + Partner, delegate { Send(PetCommand.Visit); }));
            menu.Items.Add(Item("挥挥手", delegate { Send(PetCommand.Wave); }));
            menu.Items.Add(Item("散步一会儿", delegate { Send(PetCommand.Walk); }));
            rest.Header = "坐下休息";
            rest.Click += delegate { Send(PetCommand.Rest); };
            menu.Items.Add(rest);
            var roam = new MenuItem { Header = "自由走动", IsCheckable = true, IsChecked = true };
            roam.Click += delegate { Roaming = roam.IsChecked; Send(Roaming ? PetCommand.Touch : PetCommand.StopWalking); };
            menu.Items.Add(roam);
            menu.Items.Add(new Separator());
            var sizes = new MenuItem { Header = "角色大小" };
            foreach (var size in new[] { 210, 280, 365 })
            {
                int height = size;
                sizes.Items.Add(Item(size == 210 ? "小" : size == 280 ? "标准" : "大",
                    delegate { Send(PetCommand.Touch); Rect area = WorkArea(); Place(height, Center, area.Bottom, area); }));
            }
            menu.Items.Add(sizes);
            menu.Items.Add(Item("退出双人桌宠", delegate { Application.Current.Shutdown(); }));
            menu.Opened += delegate { Send(PetCommand.Touch); };
            portrait.ContextMenu = menu;
        }

        private static MenuItem Item(string label, RoutedEventHandler action)
        {
            var item = new MenuItem { Header = label };
            item.Click += action;
            return item;
        }

        private void EnterSpeech()
        {
            var dialog = new Window { Title = Kirito ? "让桐人念一句" : "让亚丝娜念一句", Owner = this, Width = 380,
                SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, Topmost = true };
            var panel = new StackPanel { Margin = new Thickness(16) };
            var language = new ComboBox { ItemsSource = new[] { "输入日文", "输入中文，译成日文朗读" }, SelectedIndex = 0,
                Margin = new Thickness(0, 0, 0, 10) };
            var input = new TextBox { MaxLength = 120, MinHeight = 60, TextWrapping = TextWrapping.Wrap,
                Padding = new Thickness(6), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            AutomationProperties.SetName(language, "输入语言");
            AutomationProperties.SetName(input, "要念的文字");
            var go = new Button { Content = "朗读", IsDefault = true, IsEnabled = false, MinWidth = 72,
                HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            input.TextChanged += delegate { go.IsEnabled = !String.IsNullOrWhiteSpace(input.Text); };
            go.Click += delegate { dialog.DialogResult = true; };
            panel.Children.Add(language); panel.Children.Add(input); panel.Children.Add(go);
            dialog.Content = panel;
            dialog.Loaded += delegate { input.Focus(); };
            editingSpeech = true;
            bool accepted;
            try { accepted = dialog.ShowDialog() == true; }
            finally { editingSpeech = false; }
            if (accepted && CustomSpeech != null) CustomSpeech(input.Text.Trim(), language.SelectedIndex == 0);
        }

        private void ChangeOutfit(Outfit selected)
        {
            model.Wear(selected);
            outfit=selected;
            foreach(MenuItem item in wardrobeMenu.Items) item.IsChecked=item.Tag==outfit;
            try {Wardrobe.Save(outfitFile,outfit);}
            catch(IOException) {ShowSaveError();}
            catch(UnauthorizedAccessException) {ShowSaveError();}
        }

        private void ShowSaveError()
        {
            MessageBox.Show(this,"衣服已换好，但这次选择未能保存到本机。","换装");
        }

        private void Send(PetCommand command)
        {
            if (Command != null) Command(this, command);
        }

        private Point Pointer(MouseEventArgs e)
        {
            Point pixels = PointToScreen(e.GetPosition(this));
            return PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(pixels);
        }

        private void Press(object sender, MouseButtonEventArgs e)
        {
            pointerStart = Pointer(e);
            windowStart = new Point(Left, Top);
            dragging = false;
            pressed = portrait.CaptureMouse();
            if (pressed) Send(PetCommand.Touch);
            e.Handled = true;
        }

        private void MovePointer(object sender, MouseEventArgs e)
        {
            if (portrait.ActualWidth>0 && portrait.ActualHeight>0)
            {
                Point position=e.GetPosition(portrait);
                model.Look(2*position.X/portrait.ActualWidth-1,1-2*position.Y/portrait.ActualHeight);
            }
            if (!pressed) return;
            if (e.LeftButton != MouseButtonState.Pressed) { FinishPointer(false); return; }
            Vector delta = Pointer(e) - pointerStart;
            if (!dragging && Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            dragging = true;
            Left = windowStart.X + delta.X;
            Top = windowStart.Y + delta.Y;
        }

        private void Release(object sender, MouseButtonEventArgs e)
        {
            if (!pressed) return;
            FinishPointer(true);
            e.Handled = true;
        }

        private void FinishPointer(bool released)
        {
            pressed = false;
            if (portrait.IsMouseCaptured) portrait.ReleaseMouseCapture();
            if (dragging) Place(Height, Center, Feet, WorkArea());
            if (dragging || released) Send(dragging ? PetCommand.Drop : PetCommand.Talk);
            dragging = false;
        }

        internal Rect WorkArea()
        {
            var source = PresentationSource.FromVisual(this);
            if (source == null) return SystemParameters.WorkArea;
            return Taskbar.Lane(new WindowInteropHelper(this).Handle, source.CompositionTarget.TransformFromDevice);
        }

        internal void Place(double height, double center, double feet, Rect area)
        {
            Height = Math.Min(height, Math.Min(area.Height, area.Width / PetArt.Aspect));
            Width = Height * PetArt.Aspect;
            Left = Math.Max(area.Left, Math.Min(area.Right - Width, center - Width / 2));
            Top = Math.Max(area.Top, Math.Min(area.Bottom - Height, feet - Height));
        }

        internal void Render(Pose pose, bool facingRight, double age, int blink, double seconds)
        {
            model.Animate(pose,facingRight,age,blink,seconds);
            if (displayedPose != pose)
            {
                displayedPose = pose;
                rest.Header = pose == Pose.Sit ? "站起来" : "坐下休息";
                AutomationProperties.SetItemStatus(portrait, pose == Pose.Sit ? "坐下休息" :
                    pose == Pose.Walk ? "行走" : pose == Pose.Wave ? "挥手" : "待机");
            }
        }

        internal void Say(string line)
        {
            text.Text = line;
            bubble.IsOpen = IsVisible;
        }

        internal void HideBubble() { bubble.IsOpen = false; }
    }
}
