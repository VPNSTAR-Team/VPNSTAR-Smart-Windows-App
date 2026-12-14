using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VpnStar
{
    /// <summary>Small helpers that build the dark-red "VPN STAR" look in code.</summary>
    internal static class Ui
    {
        public static Brush Make(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            br.Freeze();
            return br;
        }

        public static readonly Brush Red = Make(255, 0xE5, 0x39, 0x35);
        public static readonly Brush Green = Make(255, 0x22, 0xC5, 0x5E);
        public static readonly Brush Amber = Make(255, 0xF5, 0x9E, 0x0B);
        public static readonly Brush TextB = Make(255, 0xFB, 0xEF, 0xEF);
        public static readonly Brush Muted = Make(255, 0xD7, 0xA9, 0xA9);
        public static readonly Brush ErrorB = Make(255, 0xFF, 0x8A, 0x80);
        public static readonly Brush White = Make(255, 255, 255, 255);
        public static readonly Brush PanelBg = Make(0x33, 0, 0, 0);
        public static readonly Brush PanelBorder = Make(0x33, 255, 255, 255);
        public static readonly Brush FieldBg = Make(0x22, 0, 0, 0);
        public static readonly Brush FieldBorder = Make(0x66, 255, 255, 255);
        public static readonly Brush Soft = Make(0x1F, 255, 255, 255);
        public static readonly Brush SoftRow = Make(0x14, 255, 255, 255);
        public static readonly Brush SelectedRow = Make(0x33, 0xE5, 0x39, 0x35);
        public static readonly Brush TrackOff = Make(0x55, 255, 255, 255);
        public static readonly Brush DropBg = Make(255, 0x2B, 0x08, 0x08);

        public static TextBlock T(string text, double size, bool bold, Brush fg)
        {
            TextBlock t = new TextBlock();
            t.Text = text;
            t.FontSize = size;
            t.FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal;
            t.Foreground = fg;
            t.TextWrapping = TextWrapping.Wrap;
            t.VerticalAlignment = VerticalAlignment.Center;
            return t;
        }

        public static System.Windows.Shapes.Path Icon(string data, Brush fill, double size)
        {
            System.Windows.Shapes.Path p = new System.Windows.Shapes.Path();
            p.Data = Geometry.Parse(data);
            p.Fill = fill;
            p.Stretch = Stretch.Uniform;
            p.Width = size;
            p.Height = size;
            p.VerticalAlignment = VerticalAlignment.Center;
            p.HorizontalAlignment = HorizontalAlignment.Center;
            return p;
        }

        /// <summary>Small colored badge with a short text (FREE, AI).</summary>
        public static Border Badge(string text, Brush bg)
        {
            Border b = new Border();
            b.Background = bg;
            b.CornerRadius = new CornerRadius(5);
            b.Padding = new Thickness(5, 1, 5, 1);
            b.HorizontalAlignment = HorizontalAlignment.Center;
            b.VerticalAlignment = VerticalAlignment.Center;
            b.Child = T(text, 9, true, White);
            return b;
        }

        /// <summary>Icon of a server entry: flag of the country, a star for the Smart server, YouTube logo, FREE / AI badge.</summary>
        public static FrameworkElement ServerIcon(string code)
        {
            if (code == Countries.Smart) return Icon(Icons.Star, Amber, 20);
            if (code == "ytb")
            {
                Grid g = new Grid();
                g.Width = 24;
                g.Height = 17;
                g.VerticalAlignment = VerticalAlignment.Center;
                g.HorizontalAlignment = HorizontalAlignment.Center;
                Border bg = new Border();
                bg.CornerRadius = new CornerRadius(5);
                bg.Background = Make(255, 255, 0, 0);
                g.Children.Add(bg);
                System.Windows.Shapes.Path tri = Icon(Icons.Play, White, 9);
                tri.Margin = new Thickness(2, 0, 0, 0);
                g.Children.Add(tri);
                return g;
            }
            if (code == "free") return Badge("FREE", Green);
            if (code == "ais") return Badge("AI", Make(255, 0x7C, 0x3A, 0xED));
            ImageSource flag = Assets.Flag(Countries.IsoOf(code));
            if (flag != null)
            {
                Image img = new Image();
                img.Source = flag;
                img.Width = 24;
                img.Height = 16;
                img.Stretch = Stretch.Uniform;
                img.VerticalAlignment = VerticalAlignment.Center;
                img.HorizontalAlignment = HorizontalAlignment.Center;
                return img;
            }
            return T(Countries.IsoOf(code), 11, true, Muted);
        }

        public static Border Card(UIElement child)
        {
            return Card(child, 16);
        }

        public static Border Card(UIElement child, double padding)
        {
            Border b = new Border();
            b.CornerRadius = new CornerRadius(20);
            b.Background = PanelBg;
            b.BorderBrush = PanelBorder;
            b.BorderThickness = new Thickness(1);
            b.Padding = new Thickness(padding);
            b.Child = child;
            return b;
        }

        public static Border Btn(UIElement content, Brush bg, double radius, double height, Action click)
        {
            Border b = new Border();
            b.CornerRadius = new CornerRadius(radius);
            b.Background = bg;
            if (height > 0) b.Height = height;
            b.Cursor = Cursors.Hand;
            b.Padding = new Thickness(16, 0, 16, 0);
            b.Child = content;
            b.MouseEnter += delegate { b.Opacity = 0.88; };
            b.MouseLeave += delegate { b.Opacity = 1.0; };
            b.MouseLeftButtonUp += delegate { if (click != null) click(); };
            return b;
        }

        public static StackPanel IconText(string iconData, string text, double iconSize, double fontSize, bool bold, Brush fg)
        {
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.HorizontalAlignment = HorizontalAlignment.Center;
            sp.VerticalAlignment = VerticalAlignment.Center;
            if (iconData != null)
            {
                System.Windows.Shapes.Path ic = Icon(iconData, fg, iconSize);
                ic.Margin = new Thickness(0, 0, 10, 0);
                sp.Children.Add(ic);
            }
            sp.Children.Add(T(text, fontSize, bold, fg));
            return sp;
        }

        public static Border IconButton(string iconData, Action click)
        {
            Border b = new Border();
            b.Width = 44;
            b.Height = 44;
            b.CornerRadius = new CornerRadius(22);
            b.Background = Brushes.Transparent;
            b.Cursor = Cursors.Hand;
            b.Child = Icon(iconData, Muted, 22);
            b.MouseEnter += delegate { b.Background = Soft; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonUp += delegate { if (click != null) click(); };
            return b;
        }

        // ---------------------------------------------------------------- text inputs

        private static ControlTemplate HostTemplate(Type controlType)
        {
            FrameworkElementFactory host = new FrameworkElementFactory(typeof(ScrollViewer));
            host.Name = "PART_ContentHost";
            host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
            host.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
            ControlTemplate t = new ControlTemplate(controlType);
            t.VisualTree = host;
            return t;
        }

        public static TextBox Tb(string value, bool ltr, Action<string> changed)
        {
            TextBox tb = new TextBox();
            tb.Text = value ?? "";
            tb.Foreground = TextB;
            tb.CaretBrush = Red;
            tb.Background = Brushes.Transparent;
            tb.BorderThickness = new Thickness(0);
            tb.FontSize = 15;
            tb.VerticalContentAlignment = VerticalAlignment.Center;
            tb.Padding = new Thickness(2, 8, 2, 8);
            tb.Template = HostTemplate(typeof(TextBox));
            if (ltr) tb.FlowDirection = FlowDirection.LeftToRight;
            tb.TextChanged += delegate { if (changed != null) changed(tb.Text); };
            return tb;
        }

        public static PasswordBox Pb(string value, Action<string> changed)
        {
            PasswordBox pb = new PasswordBox();
            pb.Password = value ?? "";
            pb.Foreground = TextB;
            pb.CaretBrush = Red;
            pb.Background = Brushes.Transparent;
            pb.BorderThickness = new Thickness(0);
            pb.FontSize = 15;
            pb.VerticalContentAlignment = VerticalAlignment.Center;
            pb.Padding = new Thickness(2, 8, 2, 8);
            pb.Template = HostTemplate(typeof(PasswordBox));
            pb.FlowDirection = FlowDirection.LeftToRight;
            pb.PasswordChanged += delegate { if (changed != null) changed(pb.Password); };
            return pb;
        }

        public static Border FieldBox(Control input, string iconData)
        {
            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            if (iconData != null)
            {
                System.Windows.Shapes.Path ic = Icon(iconData, Muted, 20);
                ic.Margin = new Thickness(12, 0, 8, 0);
                Grid.SetColumn(ic, 0);
                grid.Children.Add(ic);
            }
            else
            {
                input.Margin = new Thickness(12, 0, 8, 0);
            }
            Grid.SetColumn(input, 1);
            grid.Children.Add(input);

            Border box = new Border();
            box.CornerRadius = new CornerRadius(14);
            box.Background = FieldBg;
            box.BorderBrush = FieldBorder;
            box.BorderThickness = new Thickness(1);
            box.MinHeight = 42;
            box.Child = grid;
            input.GotKeyboardFocus += delegate { box.BorderBrush = Red; };
            input.LostKeyboardFocus += delegate { box.BorderBrush = FieldBorder; };
            return box;
        }

        public static StackPanel Labeled(string label, UIElement box)
        {
            StackPanel sp = new StackPanel();
            sp.Margin = new Thickness(0, 0, 0, 8);
            TextBlock l = T(label, 11, false, Muted);
            l.Margin = new Thickness(4, 0, 4, 2);
            sp.Children.Add(l);
            sp.Children.Add(box);
            return sp;
        }

        // ---------------------------------------------------------------- toggles

        public static FrameworkElement Check(bool on, string text, Action<bool> changed)
        {
            bool state = on;
            Border box = new Border();
            box.Width = 22;
            box.Height = 22;
            box.CornerRadius = new CornerRadius(6);
            box.BorderThickness = new Thickness(2);
            box.VerticalAlignment = VerticalAlignment.Center;
            System.Windows.Shapes.Path tick = Icon(Icons.Check, White, 14);
            Action refresh = delegate
            {
                box.Background = state ? Red : Brushes.Transparent;
                box.BorderBrush = state ? Red : Muted;
                box.Child = state ? tick : null;
            };
            refresh();
            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.Cursor = Cursors.Hand;
            row.Background = Brushes.Transparent;
            row.Margin = new Thickness(0, 4, 0, 0);
            row.Children.Add(box);
            TextBlock tb = T(text, 14, false, TextB);
            tb.Margin = new Thickness(10, 0, 0, 0);
            row.Children.Add(tb);
            row.MouseLeftButtonUp += delegate
            {
                state = !state;
                refresh();
                if (changed != null) changed(state);
            };
            return row;
        }

        public static FrameworkElement Switch(bool on, Action<bool> changed)
        {
            bool state = on;
            Border track = new Border();
            track.Width = 46;
            track.Height = 26;
            track.CornerRadius = new CornerRadius(13);
            track.Cursor = Cursors.Hand;
            System.Windows.Shapes.Ellipse thumb = new System.Windows.Shapes.Ellipse();
            thumb.Width = 20;
            thumb.Height = 20;
            thumb.Fill = White;
            thumb.Margin = new Thickness(3);
            track.Child = thumb;
            Action refresh = delegate
            {
                track.Background = state ? Green : TrackOff;
                thumb.HorizontalAlignment = state ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            };
            refresh();
            track.MouseLeftButtonUp += delegate
            {
                state = !state;
                refresh();
                if (changed != null) changed(state);
            };
            return track;
        }

        public static Grid SwitchRow(string text, bool on, Action<bool> changed)
        {
            Grid g = new Grid();
            g.Margin = new Thickness(0, 2, 0, 2);
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock t = T(text, 14, false, TextB);
            Grid.SetColumn(t, 0);
            FrameworkElement sw = Switch(on, changed);
            Grid.SetColumn(sw, 1);
            g.Children.Add(t);
            g.Children.Add(sw);
            return g;
        }

        public static Border RadioRow(string title, string sub, Brush subBrush, bool selected, Action click)
        {
            Border row = new Border();
            row.CornerRadius = new CornerRadius(14);
            row.Background = selected ? SelectedRow : SoftRow;
            row.BorderBrush = selected ? Red : Brushes.Transparent;
            row.BorderThickness = new Thickness(1);
            row.Padding = new Thickness(10, 8, 10, 8);
            row.Margin = new Thickness(0, 0, 0, 6);
            row.Cursor = Cursors.Hand;

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Grid radio = new Grid();
            radio.Width = 20;
            radio.Height = 20;
            radio.VerticalAlignment = VerticalAlignment.Center;
            System.Windows.Shapes.Ellipse ring = new System.Windows.Shapes.Ellipse();
            ring.Stroke = selected ? Red : Muted;
            ring.StrokeThickness = 2;
            radio.Children.Add(ring);
            if (selected)
            {
                System.Windows.Shapes.Ellipse dot = new System.Windows.Shapes.Ellipse();
                dot.Width = 10;
                dot.Height = 10;
                dot.Fill = Red;
                radio.Children.Add(dot);
            }
            radio.Margin = new Thickness(0, 0, 10, 0);
            Grid.SetColumn(radio, 0);
            g.Children.Add(radio);

            StackPanel texts = new StackPanel();
            texts.Children.Add(T(title, 14, selected, TextB));
            if (!string.IsNullOrEmpty(sub)) texts.Children.Add(T(sub, 11, false, subBrush));
            Grid.SetColumn(texts, 1);
            g.Children.Add(texts);

            row.Child = g;
            row.MouseLeftButtonUp += delegate { if (click != null) click(); };
            return row;
        }
    }
}
