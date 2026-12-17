using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace VpnStar
{
    internal sealed class MainWindow : Window
    {
        private enum Screen { Home, Settings, Log }

        private readonly AppSettings S;
        private readonly Controller C = new Controller();
        private Screen screen = Screen.Home;

        private string user = "", pass = "";
        private bool saveLogin;
        private Proto proto;
        private string country;

        // parts of the home screen that change with the connection state
        private Border connectBtn, pill;
        private TextBlock connectText, pillText, errText;
        private System.Windows.Shapes.Ellipse dot;
        private TextBlock logText;
        private System.Windows.Controls.Image flagImg;
        private TextBlock timerText;
        private Border noticeBox;
        private System.Windows.Threading.DispatcherTimer timer;
        private ScrollViewer logScroll;

        private bool serversOpen, linksOpen;     // the two collapsible sections of the home screen
        private TextBlock serversSummary;

        private System.Windows.Forms.NotifyIcon tray;
        private bool exiting;

        public MainWindow()
        {
            S = Store.Load();
            Log.SetDomains(S.Domain1, S.Domain2, S.Server);
            Str.Lang = S.Lang;
            bool foundLogin = Store.LoadLogin(out user, out pass);
            saveLogin = S.Remember;
            // until the user has saved a login of their own, both fields start with this real value (not a hint)
            if (!saveLogin || !foundLogin) { user = "vpnstar"; pass = "vpnstar"; }
            proto = S.DefaultProto;
            country = S.Country;

            Title = "VPN STAR";
            Width = 400;
            Height = 540;
            MinWidth = 360;
            MinHeight = 320;
            MaxHeight = SystemParameters.WorkArea.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new LinearGradientBrush(Color.FromRgb(0x3A, 0x05, 0x05), Color.FromRgb(0x1C, 0x02, 0x02), 90);
            FontFamily = new FontFamily("Segoe UI, Tahoma, Arial");
            UseLayoutRounding = true;
            ImageSource ic = Assets.WindowIcon();
            if (ic != null) Icon = ic;

            C.StateChanged += delegate { Dispatcher.BeginInvoke(new Action(OnVpnState)); };
            Log.Changed += delegate { Dispatcher.BeginInvoke(new Action(OnLogChanged)); };

            timer = new System.Windows.Threading.DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(1);
            timer.Tick += delegate { UpdateTimer(); };
            timer.Start();

            BuildTray();
            Closing += OnWindowClosing;
            PreviewKeyDown += OnKey;
            Render();

            // remove anything an earlier crash may have left behind
            System.Threading.Thread cleanup = new System.Threading.Thread(delegate ()
            {
                Vpn.Hangup();
                KillSwitch.Remove();
                HostsPin.Unpin();
            });
            cleanup.IsBackground = true;
            cleanup.Start();
        }

        // ------------------------------------------------------------------ tray / exit

        private void BuildTray()
        {
            tray = new System.Windows.Forms.NotifyIcon();
            tray.Icon = Assets.TrayIcon();
            tray.Text = "VPN STAR";
            tray.Visible = true;
            tray.DoubleClick += delegate { ShowFromTray(); };
            UpdateTrayMenu();
        }

        private void UpdateTrayMenu()
        {
            System.Windows.Forms.MenuItem show = new System.Windows.Forms.MenuItem(Str.Get("tray_show"), delegate { ShowFromTray(); });
            System.Windows.Forms.MenuItem exit = new System.Windows.Forms.MenuItem(Str.Get("tray_exit"), delegate { ExitApp(); });
            tray.ContextMenu = new System.Windows.Forms.ContextMenu(new System.Windows.Forms.MenuItem[] { show, exit });
        }

        private void ShowFromTray()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }

        private void ExitApp()
        {
            exiting = true;
            C.StopAndWait(10000);
            KillSwitch.Remove();
            HostsPin.Unpin();
            tray.Visible = false;
            tray.Dispose();
            Application.Current.Shutdown();
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (exiting) return;
            if (C.Busy)
            {
                e.Cancel = true;
                Hide();
                tray.ShowBalloonTip(3000, "VPN STAR", Str.Get("tray_running"), System.Windows.Forms.ToolTipIcon.Info);
                return;
            }
            ExitApp();
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && screen == Screen.Home && !C.Busy)
            {
                e.Handled = true;
                OnConnect();
            }
        }

        // ------------------------------------------------------------------ state

        private void OnVpnState() { UpdateStateUi(); }

        private void OnLogChanged()
        {
            if (logText != null && screen == Screen.Log)
            {
                logText.Text = Log.All();
                if (logScroll != null) logScroll.ScrollToEnd();
            }
            if (errText != null && C.State == VpnState.Error) errText.Text = Log.Last();
        }

        private void UpdateStateUi()
        {
            VpnState st = C.State;
            Brush col = st == VpnState.Connected ? Ui.Green : (st == VpnState.Connecting ? Ui.Amber : Ui.Red);
            string label;
            switch (st)
            {
                case VpnState.Connected: label = Str.Get("st_connected"); break;
                case VpnState.Connecting: label = Str.Get("st_connecting"); break;
                case VpnState.Error: label = Str.Get("st_error"); break;
                default: label = Str.Get("st_idle"); break;
            }
            if (connectBtn != null)
            {
                connectBtn.Background = col;
                connectText.Text = C.Busy ? Str.Get("disconnect") : Str.Get("connect");
            }
            if (pill != null)
            {
                pill.BorderBrush = col;
                dot.Fill = col;
                pillText.Foreground = col;
                pillText.Text = label;
            }
            if (errText != null)
            {
                bool showErr = st == VpnState.Error && C.Notice != 1;
                errText.Text = showErr ? Log.Last() : "";
                errText.Visibility = showErr ? Visibility.Visible : Visibility.Collapsed;
            }
            if (flagImg != null)
            {
                ImageSource fi = st == VpnState.Connected ? Assets.Flag(C.FlagIso) : null;
                flagImg.Source = fi;
                flagImg.Visibility = fi != null ? Visibility.Visible : Visibility.Collapsed;
            }
            if (noticeBox != null) noticeBox.Visibility = C.Notice == 1 ? Visibility.Visible : Visibility.Collapsed;
            UpdateTimer();
            try { tray.Text = "VPN STAR - " + label; } catch (Exception) { }
        }

        private void UpdateTimer()
        {
            if (timerText == null) return;
            DateTime? at = C.ConnectedAt;
            if (C.State == VpnState.Connected && at.HasValue)
            {
                TimeSpan t = DateTime.UtcNow - at.Value;
                if (t < TimeSpan.Zero) t = TimeSpan.Zero;
                timerText.Text = string.Format("{0:00}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds);
                timerText.Visibility = Visibility.Visible;
            }
            else
            {
                timerText.Text = "";
                timerText.Visibility = Visibility.Collapsed;
            }
        }

        private void OnConnect()
        {
            if (C.Busy) { C.Stop(); return; }
            S.Remember = saveLogin;
            Store.Save(S);
            Store.SaveLogin(saveLogin, user, pass);
            C.Start(proto, user, pass, S);
        }

        private void Save() { Store.Save(S); }

        private static void OpenUrl(string url)
        {
            try { Process.Start(url); } catch (Exception) { }
        }

        // ------------------------------------------------------------------ screens

        private void Render()
        {
            FlowDirection = Str.Lang == "fa" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            connectBtn = null; pill = null; errText = null; logText = null; logScroll = null; serversSummary = null;
            flagImg = null; timerText = null; noticeBox = null;
            if (screen == Screen.Home)
            {
                SizeToContent = SizeToContent.Height;     // the window fits the content, no scrolling needed
            }
            else
            {
                SizeToContent = SizeToContent.Manual;
                Height = Math.Min(620, SystemParameters.WorkArea.Height);
            }
            switch (screen)
            {
                case Screen.Home: Content = BuildHome(); break;
                case Screen.Settings: Content = BuildSettings(); break;
                default: Content = BuildLog(); break;
            }
            UpdateStateUi();
        }

        private void GoTo(Screen s) { screen = s; Render(); }

        private static void Add(Panel p, UIElement e, double bottom)
        {
            FrameworkElement fe = e as FrameworkElement;
            if (fe != null) fe.Margin = new Thickness(fe.Margin.Left, fe.Margin.Top, fe.Margin.Right, bottom);
            p.Children.Add(e);
        }

        private string SummaryText()
        {
            return Countries.NameOf(country) + "  \u2022  " + proto.DisplayName();
        }

        /// <summary>A card with a header (title, optional summary, arrow) that opens and closes its content.</summary>
        private UIElement Section(string title, TextBlock summary, UIElement content, bool open, Action<bool> changed)
        {
            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock t = Ui.T(title, 14, true, Ui.TextB);
            Grid.SetColumn(t, 0);
            head.Children.Add(t);
            if (summary != null)
            {
                summary.Margin = new Thickness(10, 0, 10, 0);
                summary.TextTrimming = TextTrimming.CharacterEllipsis;
                summary.TextWrapping = TextWrapping.NoWrap;
                Grid.SetColumn(summary, 1);
                head.Children.Add(summary);
            }
            System.Windows.Shapes.Path chevron = Ui.Icon(Icons.Chevron, Ui.Muted, 20);
            RotateTransform rot = new RotateTransform(open ? 180 : 0);
            chevron.RenderTransformOrigin = new Point(0.5, 0.5);
            chevron.RenderTransform = rot;
            Grid.SetColumn(chevron, 2);
            head.Children.Add(chevron);

            Border headBorder = new Border();
            headBorder.Padding = new Thickness(14, 11, 14, 11);
            headBorder.Background = Brushes.Transparent;
            headBorder.Cursor = Cursors.Hand;
            headBorder.Child = head;

            Border body = new Border();
            body.Padding = new Thickness(14, 0, 14, 12);
            body.Child = content;
            body.Visibility = open ? Visibility.Visible : Visibility.Collapsed;

            headBorder.MouseLeftButtonUp += delegate
            {
                bool now = body.Visibility != Visibility.Visible;
                body.Visibility = now ? Visibility.Visible : Visibility.Collapsed;
                rot.Angle = now ? 180 : 0;
                if (changed != null) changed(now);
            };

            StackPanel inner = new StackPanel();
            inner.Children.Add(headBorder);
            inner.Children.Add(body);
            Border card = new Border();
            card.CornerRadius = new CornerRadius(18);
            card.Background = Ui.PanelBg;
            card.BorderBrush = Ui.PanelBorder;
            card.BorderThickness = new Thickness(1);
            card.Child = inner;
            return card;
        }

        private UIElement BuildHome()
        {
            StackPanel sp = new StackPanel();
            sp.Margin = new Thickness(14, 6, 14, 12);
            sp.MaxWidth = 460;

            // header row: log (start) | logo | settings (end)
            Grid top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Border logBtn = Ui.IconButton(Icons.List, delegate { GoTo(Screen.Log); });
            Border setBtn = Ui.IconButton(Icons.Tune, delegate { GoTo(Screen.Settings); });
            logBtn.VerticalAlignment = VerticalAlignment.Top;
            setBtn.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(logBtn, 0);
            Grid.SetColumn(setBtn, 2);
            top.Children.Add(logBtn);
            top.Children.Add(setBtn);
            ImageSource logo = Assets.Logo();
            if (logo != null)
            {
                Image img = new Image();
                img.Source = logo;
                img.Height = 92;
                img.Stretch = Stretch.Uniform;
                img.HorizontalAlignment = HorizontalAlignment.Center;
                Grid.SetColumn(img, 1);
                top.Children.Add(img);
            }
            Add(sp, top, 4);

            // status pill
            pill = new Border();
            pill.CornerRadius = new CornerRadius(20);
            pill.Background = Ui.FieldBg;
            pill.BorderThickness = new Thickness(1);
            pill.Padding = new Thickness(14, 5, 14, 5);
            pill.HorizontalAlignment = HorizontalAlignment.Center;
            StackPanel pillRow = new StackPanel();
            pillRow.Orientation = Orientation.Horizontal;
            dot = new System.Windows.Shapes.Ellipse();
            dot.Width = 9;
            dot.Height = 9;
            dot.Margin = new Thickness(0, 0, 8, 0);
            dot.VerticalAlignment = VerticalAlignment.Center;
            pillText = Ui.T("", 13, true, Ui.Red);
            pillRow.Children.Add(dot);
            pillRow.Children.Add(pillText);
            flagImg = new System.Windows.Controls.Image();
            flagImg.Width = 22;
            flagImg.Height = 15;
            flagImg.Stretch = Stretch.Uniform;
            flagImg.Margin = new Thickness(8, 0, 0, 0);
            flagImg.VerticalAlignment = VerticalAlignment.Center;
            flagImg.Visibility = Visibility.Collapsed;
            pillRow.Children.Add(flagImg);
            pill.Child = pillRow;
            Add(sp, pill, 10);

            // the main button: red when disconnected, amber while connecting, green when connected
            StackPanel btnContent = new StackPanel();
            btnContent.Orientation = Orientation.Horizontal;
            btnContent.HorizontalAlignment = HorizontalAlignment.Center;
            btnContent.VerticalAlignment = VerticalAlignment.Center;
            System.Windows.Shapes.Path pw = Ui.Icon(Icons.Power, Ui.White, 24);
            pw.Margin = new Thickness(0, 0, 10, 0);
            connectText = Ui.T("", 16, true, Ui.White);
            connectText.HorizontalAlignment = HorizontalAlignment.Center;
            timerText = Ui.T("", 12, false, Ui.White);
            timerText.HorizontalAlignment = HorizontalAlignment.Center;
            timerText.Visibility = Visibility.Collapsed;
            StackPanel textCol = new StackPanel();
            textCol.VerticalAlignment = VerticalAlignment.Center;
            textCol.Children.Add(connectText);
            textCol.Children.Add(timerText);
            btnContent.Children.Add(pw);
            btnContent.Children.Add(textCol);
            connectBtn = Ui.Btn(btnContent, Ui.Red, 26, 54, OnConnect);
            Add(sp, connectBtn, 8);

            // shown when the login keeps failing: the account has expired
            noticeBox = new Border();
            noticeBox.CornerRadius = new CornerRadius(14);
            noticeBox.Background = Ui.SelectedRow;
            noticeBox.BorderBrush = Ui.Red;
            noticeBox.BorderThickness = new Thickness(1);
            noticeBox.Padding = new Thickness(12, 10, 12, 10);
            noticeBox.Visibility = Visibility.Collapsed;
            TextBlock noticeText = Ui.T(Str.Get("account_expired"), 13, true, Ui.ErrorB);
            noticeBox.Child = noticeText;
            Add(sp, noticeBox, 8);

            errText = Ui.T("", 12, false, Ui.ErrorB);
            errText.Visibility = Visibility.Collapsed;
            Add(sp, errText, 6);

            // login card
            StackPanel login = new StackPanel();
            login.Children.Add(Ui.Labeled(Str.Get("username"), Ui.FieldBox(Ui.Tb(user, true, delegate (string v) { user = v; }), Icons.Person)));
            login.Children.Add(Ui.Labeled(Str.Get("password"), Ui.FieldBox(Ui.Pb(pass, delegate (string v) { pass = v; }), Icons.Lock)));
            login.Children.Add(Ui.Check(saveLogin, Str.Get("remember_login"), delegate (bool v) { saveLogin = v; }));
            Add(sp, Ui.Card(login, 12), 10);

            // section 1 (closed by default): country and protocol
            StackPanel servers = new StackPanel();
            servers.Children.Add(BuildCountryPicker());
            TextBlock protoLabel = Ui.T(Str.Get("protocol"), 11, false, Ui.Muted);
            protoLabel.Margin = new Thickness(4, 0, 4, 4);
            servers.Children.Add(protoLabel);
            foreach (Proto p in new Proto[] { Proto.Smart, Proto.L2TP, Proto.SSTP, Proto.PPTP })
            {
                Proto pp = p;
                string title = pp.DisplayName() + (pp == Proto.Smart ? "  \u2605 " + Str.Get("recommended") : "");
                string sub = null;
                Brush subBrush = Ui.Muted;
                if (pp == Proto.Smart) sub = Str.Get("smart_hint");
                if (!pp.Ready()) sub = Str.Get("coming_soon");
                if (pp.Emergency()) { sub = Str.Get("emergency"); subBrush = Ui.ErrorB; }
                servers.Children.Add(Ui.RadioRow(title, sub, subBrush, proto == pp, delegate { proto = pp; Render(); }));
            }
            serversSummary = Ui.T(SummaryText(), 11, false, Ui.Muted);
            Add(sp, Section(Str.Get("country_protocol"), serversSummary, servers, serversOpen, delegate (bool o) { serversOpen = o; }), 10);

            // section 2 (closed by default): buy an account - website and Telegram bot
            StackPanel links = new StackPanel();
            links.Children.Add(LinkRow(Icons.Globe, Str.Get("website"), "https://www.vipshopstar.com"));
            links.Children.Add(LinkRow(Icons.Send, Str.Get("telegram_bot"), "https://t.me/vpnstaropen_bot"));
            Version asmVer = Assembly.GetExecutingAssembly().GetName().Version;
            TextBlock ver = Ui.T("VPN STAR  v" + asmVer.Major + "." + asmVer.Minor + "." + asmVer.Build, 11, false, Ui.Muted);
            ver.HorizontalAlignment = HorizontalAlignment.Center;
            links.Children.Add(ver);
            Add(sp, Section(Str.Get("get_account"), null, links, linksOpen, delegate (bool o) { linksOpen = o; }), 4);

            ScrollViewer sv = new ScrollViewer();
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            sp.HorizontalAlignment = HorizontalAlignment.Center;
            sv.Content = sp;
            return sv;
        }

        private UIElement LinkRow(string iconData, string title, string url)
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border circle = new Border();
            circle.Width = 42;
            circle.Height = 42;
            circle.CornerRadius = new CornerRadius(21);
            circle.Background = Ui.Red;
            circle.Child = Ui.Icon(iconData, Ui.White, 20);
            circle.Margin = new Thickness(0, 0, 12, 0);
            Grid.SetColumn(circle, 0);
            g.Children.Add(circle);

            StackPanel texts = new StackPanel();
            texts.VerticalAlignment = VerticalAlignment.Center;
            texts.Children.Add(Ui.T(title, 14, true, Ui.TextB));
            TextBlock u = Ui.T(url, 11, false, Ui.Muted);
            u.FlowDirection = FlowDirection.LeftToRight;
            u.HorizontalAlignment = HorizontalAlignment.Left;
            texts.Children.Add(u);
            Grid.SetColumn(texts, 1);
            g.Children.Add(texts);

            Border row = new Border();
            row.CornerRadius = new CornerRadius(16);
            row.Background = Ui.Soft;
            row.Padding = new Thickness(12);
            row.Margin = new Thickness(0, 0, 0, 8);
            row.Cursor = Cursors.Hand;
            row.Child = g;
            row.MouseEnter += delegate { row.Opacity = 0.85; };
            row.MouseLeave += delegate { row.Opacity = 1.0; };
            row.MouseLeftButtonUp += delegate { OpenUrl(url); };
            return row;
        }

        private UIElement BuildCountryPicker()
        {
            StackPanel sp = new StackPanel();
            sp.Margin = new Thickness(0, 0, 0, 12);
            TextBlock lab = Ui.T(Str.Get("country"), 12, false, Ui.Muted);
            lab.Margin = new Thickness(4, 0, 4, 4);
            sp.Children.Add(lab);

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Border iconHost = new Border();
            iconHost.Width = 30;
            iconHost.Margin = new Thickness(0, 0, 8, 0);
            iconHost.Child = Ui.ServerIcon(country);
            Grid.SetColumn(iconHost, 0);
            g.Children.Add(iconHost);
            TextBlock current = Ui.T(Countries.NameOf(country), 14, false, Ui.TextB);
            Grid.SetColumn(current, 1);
            g.Children.Add(current);

            Border btn = new Border();
            btn.CornerRadius = new CornerRadius(14);
            btn.Background = Ui.FieldBg;
            btn.BorderBrush = Ui.FieldBorder;
            btn.BorderThickness = new Thickness(1);
            btn.Padding = new Thickness(12, 11, 12, 11);
            btn.Cursor = Cursors.Hand;
            btn.Child = g;

            Popup pop = new Popup();
            pop.PlacementTarget = btn;
            pop.Placement = PlacementMode.Bottom;
            pop.StaysOpen = false;
            pop.AllowsTransparency = true;

            StackPanel items = new StackPanel();
            items.Children.Add(CountryItem(Countries.Smart, current, iconHost, pop));
            foreach (Country c in Countries.List) items.Children.Add(CountryItem(c.Code, current, iconHost, pop));
            ScrollViewer sv = new ScrollViewer();
            sv.MaxHeight = 280;
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            sv.Content = items;
            Border dropdown = new Border();
            dropdown.Background = Ui.DropBg;
            dropdown.BorderBrush = Ui.PanelBorder;
            dropdown.BorderThickness = new Thickness(1);
            dropdown.CornerRadius = new CornerRadius(14);
            dropdown.Padding = new Thickness(4);
            dropdown.Child = sv;
            pop.Child = dropdown;

            btn.MouseLeftButtonUp += delegate
            {
                dropdown.Width = Math.Max(200, btn.ActualWidth);
                pop.FlowDirection = FlowDirection;
                pop.IsOpen = true;
            };
            sp.Children.Add(btn);
            return sp;
        }

        private UIElement CountryItem(string code, TextBlock current, Border iconHost, Popup pop)
        {
            Border row = new Border();
            row.CornerRadius = new CornerRadius(10);
            row.Padding = new Thickness(12, 9, 12, 9);
            row.Cursor = Cursors.Hand;
            row.Background = code == country ? Ui.SelectedRow : Brushes.Transparent;
            StackPanel rowContent = new StackPanel();
            rowContent.Orientation = Orientation.Horizontal;
            Border rowIcon = new Border();
            rowIcon.Width = 30;
            rowIcon.Margin = new Thickness(0, 0, 8, 0);
            rowIcon.Child = Ui.ServerIcon(code);
            rowContent.Children.Add(rowIcon);
            rowContent.Children.Add(Ui.T(Countries.NameOf(code), 14, code == country, Ui.TextB));
            row.Child = rowContent;
            row.MouseEnter += delegate { row.Background = Ui.Soft; };
            row.MouseLeave += delegate { row.Background = code == country ? Ui.SelectedRow : Brushes.Transparent; };
            row.MouseLeftButtonUp += delegate
            {
                country = code;
                S.Country = code;
                Save();
                current.Text = Countries.NameOf(code);
                iconHost.Child = Ui.ServerIcon(code);
                if (serversSummary != null) serversSummary.Text = SummaryText();
                pop.IsOpen = false;
            };
            return row;
        }

        // ------------------------------------------------------------------ log

        private UIElement BuildLog()
        {
            Grid g = new Grid();
            g.Margin = new Thickness(16);
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel bar = new StackPanel();
            bar.Orientation = Orientation.Horizontal;
            bar.Margin = new Thickness(0, 0, 0, 10);
            Border back = Ui.Btn(Ui.T(Str.Get("back"), 14, true, Ui.White), Ui.Soft, 20, 40, delegate { GoTo(Screen.Home); });
            back.Margin = new Thickness(0, 0, 10, 0);
            Border copy = Ui.Btn(Ui.T(Str.Get("copy"), 14, true, Ui.White), Ui.Red, 20, 40, delegate
            {
                try { Clipboard.SetText(Log.All()); } catch (Exception) { }
            });
            bar.Children.Add(back);
            bar.Children.Add(copy);
            Grid.SetRow(bar, 0);
            g.Children.Add(bar);

            logText = Ui.T(Log.All(), 12, false, Ui.TextB);
            logText.FontFamily = new FontFamily("Consolas, Courier New");
            logText.FlowDirection = FlowDirection.LeftToRight;
            logText.VerticalAlignment = VerticalAlignment.Top;
            logScroll = new ScrollViewer();
            logScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            logScroll.Content = logText;
            Border card = Ui.Card(logScroll);
            Grid.SetRow(card, 1);
            g.Children.Add(card);
            logScroll.ScrollToEnd();
            return g;
        }

        // ------------------------------------------------------------------ settings

        private UIElement Field(string labelKey, string value, Action<string> set)
        {
            return Ui.Labeled(Str.Get(labelKey), Ui.FieldBox(Ui.Tb(value, true, delegate (string v) { set(v); Save(); }), null));
        }

        /// <summary>Like Field, but the content is shown as dots (used for the server domains).</summary>
        private UIElement SecretField(string labelKey, string value, Action<string> set)
        {
            return Ui.Labeled(Str.Get(labelKey), Ui.FieldBox(Ui.Pb(value, delegate (string v) { set(v); Save(); }), null));
        }

        private UIElement BuildSettings()
        {
            StackPanel sp = new StackPanel();
            sp.Margin = new Thickness(16);
            sp.MaxWidth = 460;

            StackPanel head = new StackPanel();
            head.Orientation = Orientation.Horizontal;
            Border back = Ui.Btn(Ui.T(Str.Get("back"), 14, true, Ui.White), Ui.Soft, 20, 40, delegate { GoTo(Screen.Home); });
            back.Margin = new Thickness(0, 0, 12, 0);
            head.Children.Add(back);
            head.Children.Add(Ui.T(Str.Get("settings"), 20, true, Ui.TextB));
            Add(sp, head, 14);

            StackPanel c1 = new StackPanel();
            c1.Children.Add(Field("server", S.Server, delegate (string v) { S.Server = v.Trim(); }));
            c1.Children.Add(SecretField("domain1", S.Domain1, delegate (string v) { S.Domain1 = v.Trim(); }));
            c1.Children.Add(SecretField("domain2", S.Domain2, delegate (string v) { S.Domain2 = v.Trim(); }));
            c1.Children.Add(Field("psk", S.Psk, delegate (string v) { S.Psk = v; }));
            c1.Children.Add(Field("sstp_port", S.SstpPort.ToString(), delegate (string v)
            {
                int n;
                if (int.TryParse(v, out n)) S.SstpPort = Math.Max(1, Math.Min(65535, n));
            }));
            Add(sp, Ui.Card(c1), 14);

            StackPanel c2 = new StackPanel();
            c2.Children.Add(Field("mtu", S.Mtu.ToString(), delegate (string v)
            {
                int n;
                if (int.TryParse(v, out n)) S.Mtu = Math.Max(576, Math.Min(1500, n));
            }));
            c2.Children.Add(Field("check_seconds", S.CheckSeconds.ToString(), delegate (string v)
            {
                int n;
                if (int.TryParse(v, out n)) S.CheckSeconds = Math.Max(3, Math.Min(120, n));
            }));
            c2.Children.Add(Field("dns1", S.Dns1, delegate (string v) { S.Dns1 = v.Trim(); }));
            c2.Children.Add(Field("dns2", S.Dns2, delegate (string v) { S.Dns2 = v.Trim(); }));
            Add(sp, Ui.Card(c2), 14);

            StackPanel c3 = new StackPanel();
            c3.Children.Add(Ui.SwitchRow(Str.Get("auto_reconnect"), S.AutoReconnect, delegate (bool v) { S.AutoReconnect = v; Save(); }));
            c3.Children.Add(Ui.SwitchRow(Str.Get("kill_switch"), S.KillSwitch, delegate (bool v) { S.KillSwitch = v; Save(); }));
            TextBlock hint = Ui.T(Str.Get("kill_switch_hint"), 11, false, Ui.Muted);
            hint.Margin = new Thickness(0, 4, 0, 0);
            c3.Children.Add(hint);
            Add(sp, Ui.Card(c3), 14);

            StackPanel c4 = new StackPanel();
            TextBlock dp = Ui.T(Str.Get("default_protocol"), 12, false, Ui.Muted);
            dp.Margin = new Thickness(4, 0, 4, 6);
            c4.Children.Add(dp);
            foreach (Proto p in new Proto[] { Proto.Smart, Proto.L2TP, Proto.SSTP, Proto.PPTP })
            {
                Proto pp = p;
                c4.Children.Add(Ui.RadioRow(pp.DisplayName(), pp == Proto.Smart ? Str.Get("smart_hint") : (pp.Ready() ? null : Str.Get("coming_soon")), Ui.Muted, S.DefaultProto == pp, delegate
                {
                    S.DefaultProto = pp;
                    proto = pp;
                    Save();
                    Render();
                }));
            }
            Add(sp, Ui.Card(c4), 14);

            StackPanel c5 = new StackPanel();
            TextBlock lg = Ui.T(Str.Get("language"), 12, false, Ui.Muted);
            lg.Margin = new Thickness(4, 0, 4, 8);
            c5.Children.Add(lg);
            StackPanel langRow = new StackPanel();
            langRow.Orientation = Orientation.Horizontal;
            Border fa = Ui.Btn(Ui.T("فارسی", 14, true, Ui.White), S.Lang == "fa" ? Ui.Red : Ui.Soft, 20, 40, delegate { SetLang("fa"); });
            fa.Margin = new Thickness(0, 0, 10, 0);
            Border en = Ui.Btn(Ui.T("English", 14, true, Ui.White), S.Lang == "en" ? Ui.Red : Ui.Soft, 20, 40, delegate { SetLang("en"); });
            langRow.Children.Add(fa);
            langRow.Children.Add(en);
            c5.Children.Add(langRow);
            Add(sp, Ui.Card(c5), 14);

            ScrollViewer sv = new ScrollViewer();
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            sp.HorizontalAlignment = HorizontalAlignment.Center;
            sv.Content = sp;
            return sv;
        }

        private void SetLang(string lang)
        {
            S.Lang = lang;
            Str.Lang = lang;
            Save();
            UpdateTrayMenu();
            Render();
        }
    }
}
