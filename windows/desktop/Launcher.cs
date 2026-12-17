using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace Edu3D
{
    internal sealed class Launcher
    {
        public readonly Window Window = Program.View("Launcher");
        readonly DispatcherTimer timeout = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
        readonly ComboBox inputs;
        readonly TextBox group;
        Service server;
        Service reader;
        Workspace workspace;
        Settings settings;
        Page[] pending;
        bool online;
        bool mqtt;
        bool stopping;
        bool closeAfterStop;
        int connected;

        public Launcher()
        {
            Window.Width = Math.Min(Window.Width, SystemParameters.WorkArea.Width);
            Window.Height = Math.Min(Window.Height, SystemParameters.WorkArea.Height);
            group = Get<TextBox>("Group");
            inputs = Get<ComboBox>("Inputs");
            inputs.Items.Add(Translator.Translate("Desktop.Off"));
            inputs.Items.Add(Translator.Translate("Desktop.Keyboard") + " 1–6");
            inputs.Items.Add("USB 1–6 · WSL");
            inputs.Items.Add("F13–F18");
            inputs.SelectionChanged += delegate { Get<StackPanel>("Usb").Visibility = Display(Input == InputMode.Usb); };
            inputs.SelectedIndex = (int)InputMode.Keyboard;
            Get<RadioButton>("Rehearsal").Checked += delegate { group.Text = "M1"; inputs.SelectedIndex = (int)InputMode.Keyboard; };
            Get<RadioButton>("Competition").Checked += delegate { group.Text = ""; inputs.SelectedIndex = (int)InputMode.None; };
            Get<RadioButton>("ScreensTab").Checked += delegate { ShowList(false); };
            Get<RadioButton>("OpenTab").Checked += delegate { ShowList(true); };
            Get<Button>("Power").Click += delegate
            {
                if (server == null) Open(Page.Home);
                else ConfirmStop(false);
            };
            Get<Button>("Pair").Click += delegate { Open(Page.Announcer, Page.Athlete); };
            Get<Button>("ReaderRetry").Click += async delegate
            {
                var old = reader;
                StopReader();
                if (old != null) await old.Finished;
                if (online && reader == null) StartReader();
            };
            Get<Button>("Help").Click += delegate { OpenFile(Path.Combine(Settings.Install, "LEEME.txt")); };
            Get<Button>("Data").Click += delegate
            {
                var directory = Path.Combine(Settings.Root, Rehearsal ? "ensayo" : "datos");
                OpenFile(directory, true);
            };
            foreach (var page in Page.All)
            {
                var tile = Tile(Translator.Translate(page.Key), page.Icon);
                tile.Click += delegate { Open(page); };
                Get<UniformGrid>("Tiles").Children.Add(tile);
            }
            Window.SizeChanged += delegate
            {
                Get<UniformGrid>("Tiles").Columns = Window.ActualWidth < 990 ? 2 : 3;
            };
            Window.Closing += Closing;
            timeout.Tick += delegate
            {
                timeout.Stop();
                if (!online && !stopping && server != null)
                {
                    Stop();
                    Error("Desktop.StartFailed");
                }
            };
            RenderWindows();
            SetStatus("Desktop.Idle");
        }

        bool Rehearsal { get { return Get<RadioButton>("Rehearsal").IsChecked == true; } }
        InputMode Input { get { return (InputMode)inputs.SelectedIndex; } }
        T Get<T>(string name) { return (T)Window.FindName(name); }
        static Visibility Display(bool visible) { return visible ? Visibility.Visible : Visibility.Collapsed; }
        static Brush Color(string color) { return (Brush)new BrushConverter().ConvertFromString(color); }

        void OpenFile(string path, bool directory = false)
        {
            try
            {
                if (directory) Directory.CreateDirectory(path);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception) { Error("Error", path); }
        }

        void Error(string key, string details = "")
        {
            MessageBox.Show(Window, Translator.Translate(key) + (details.Length > 0 ? "\n" + details : ""),
                Program.Brand, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        Button Tile(string title, string glyph)
        {
            var content = new DockPanel();
            var icon = new Border
            {
                Background = Color("#E1F5EF"), Width = 36, Height = 36, CornerRadius = new CornerRadius(10),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 11, 0),
                Child = new TextBlock { FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 17,
                    Text = glyph, Foreground = Color("#067965"), FontWeight = FontWeights.Normal,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            content.Children.Add(icon);
            content.Children.Add(new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center, MaxHeight = 60 });
            var button = new Button { Style = (Style)Window.FindResource("Tile"), Content = content, ToolTip = title };
            AutomationProperties.SetName(button, title);
            return button;
        }

        void ShowList(bool show)
        {
            Get<ScrollViewer>("WindowList").Visibility = Display(show);
            Get<ScrollViewer>("Catalog").Visibility = Display(!show);
            Get<Border>("Hero").Visibility = Display(!show);
        }

        void RenderWindows()
        {
            var list = Get<StackPanel>("Entries").Children;
            list.Clear();
            int count = 0;
            if (workspace != null)
            {
                foreach (var screen in workspace.Windows)
                {
                    var row = new DockPanel();
                    var close = new Button { Style = (Style)Window.FindResource("Button"), Content = "\uE711",
                        FontFamily = new FontFamily("Segoe MDL2 Assets"), Width = 52, Height = 60,
                        Margin = new Thickness(0, 0, 0, 10), ToolTip = Translator.Translate("Close") };
                    AutomationProperties.SetName(close, Translator.Translate("Close") + " · " + screen.Title);
                    close.Click += delegate { screen.Window.Close(); };
                    DockPanel.SetDock(close, Dock.Right);
                    row.Children.Add(close);
                    var focus = Tile(screen.Title, screen.Icon);
                    focus.Height = 60;
                    focus.Click += delegate { Program.Activate(screen.Window); };
                    row.Children.Add(focus);
                    list.Add(row);
                    count++;
                }
            }
            Get<TextBlock>("Count").Text = count.ToString();
            if (count == 0) list.Add(new TextBlock { Text = Translator.Translate("Desktop.Empty"),
                Margin = new Thickness(0, 25, 0, 0), Foreground = Color("#586F7F"), HorizontalAlignment = HorizontalAlignment.Center });
        }

        void SetStatus(string key)
        {
            bool idle = server == null;
            bool waiting = !idle && !online;
            Get<StackPanel>("Options").IsEnabled = idle;
            Get<Button>("Power").IsEnabled = !stopping;
            string power = Translator.Translate(idle ? "Simulation.Start" : "Simulation.Stop");
            Get<TextBlock>("PowerText").Text = power;
            AutomationProperties.SetName(Get<Button>("Power"), power);
            Get<Button>("Pair").IsEnabled = !waiting;
            Get<UniformGrid>("Tiles").IsEnabled = !waiting;
            Get<ProgressBar>("Progress").Visibility = Display(waiting);
            Get<TextBlock>("Status").Text = Translator.Translate(key);
            Get<Border>("StatusBadge").Background = Color(online ? "#D5F6E9" : waiting ? "#FFF0CB" : "#E5EBEF");
            Get<Ellipse>("Dot").Fill = Color(online ? "#04785B" : waiting ? "#B96E00" : "#748892");
            Get<TextBlock>("Details").Text = idle ? Translator.Translate("Desktop.AutoStart")
                : Translator.Translate("Platform") + " " + settings.Platform + "   ·   HTTP " + settings.Http
                    + (mqtt ? "   ·   MQTT " + settings.Mqtt : online ? "   ·   MQTT " + Translator.Translate("Error") : "");
            if (idle || !online) ShowReader("", false);
            if (waiting && !stopping) timeout.Start();
            else timeout.Stop();
        }

        void Open(params Page[] pages)
        {
            if (online)
            {
                workspace.Open(pages);
                return;
            }
            if (server != null) return;
            try
            {
                settings = new Settings(Rehearsal, Get<TextBox>("Fop").Text, group.Text, Input, Get<TextBox>("Events").Text);
                int busy = Service.BusyPort(settings);
                if (busy != 0) { Error("Desktop.Busy", "TCP " + busy); return; }
                pending = pages;
                var child = Service.Server(settings);
                child.Message += line => { if (server == child && !stopping) Receive(line); };
                child.Exited += code => { if (server == child) ServerExited(code); };
                server = child;
                SetStatus("Desktop.Starting");
                child.Start();
            }
            catch (ArgumentException e)
            {
                Error(Translator.Captions.ContainsKey(e.Message) ? e.Message : "Desktop.StartFailed");
            }
            catch (Exception)
            {
                if (server == null) Error("Desktop.StartFailed");
                else ServerExited(-1);
            }
        }

        void Receive(string line)
        {
            if (line == "OWLCMS-DESKTOP STOPPING")
            {
                online = mqtt = false;
                StopReader();
                SetStatus("Platform.Restarting");
                return;
            }
            if (online || (line != "OWLCMS-DESKTOP READY" && line != "OWLCMS-DESKTOP READY MQTT")) return;
            mqtt = line.EndsWith(" MQTT", StringComparison.Ordinal);
            online = true;
            SetStatus("Desktop.Running");
            if (workspace == null)
            {
                workspace = new Workspace(settings, Window, RenderWindows);
                workspace.Open(pending);
                pending = null;
            }
            else workspace.Reload();
            StartReader();
        }

        void StartReader()
        {
            if (!settings.UsesReader) return;
            if (!mqtt) { ShowReader("Desktop.CheckKeypads", true); return; }
            connected = 0;
            ShowReader("Desktop.Starting", false);
            try
            {
                var child = Service.Reader(settings);
                child.Message += line =>
                {
                    if (reader != child) return;
                    if (line.StartsWith("READY ", StringComparison.Ordinal)) connected++;
                    if (line.StartsWith("MQTT OFFLINE", StringComparison.Ordinal)) ShowReader("Desktop.CheckKeypads", true);
                    else if (connected >= (settings.Input == InputMode.Usb ? settings.Events.Length : 1))
                        ShowReader("Desktop.Running", false);
                };
                child.Exited += delegate
                {
                    if (reader != child) return;
                    reader = null;
                    ShowReader("Desktop.CheckKeypads", true);
                };
                reader = child;
                child.Start();
            }
            catch (Exception)
            {
                reader = null;
                ShowReader("Desktop.CheckKeypads", true);
            }
        }

        void ShowReader(string key, bool failed)
        {
            var status = Get<TextBlock>("ReaderStatus");
            status.Text = key == "" ? "" : Translator.Translate("Desktop.Keypads") + " · " + Translator.Translate(key);
            status.Foreground = Color(failed ? "#FFCE82" : "#91E7CD");
            Get<Button>("ReaderRetry").Visibility = Display(failed && mqtt);
        }

        void StopReader()
        {
            var child = reader;
            reader = null;
            if (child != null) child.Stop();
            ShowReader("", false);
        }

        void Closing(object sender, CancelEventArgs e)
        {
            if (server == null) return;
            e.Cancel = true;
            ConfirmStop(true);
        }

        void ConfirmStop(bool close)
        {
            if (stopping) { closeAfterStop |= close; return; }
            var owner = server;
            if (MessageBox.Show(Window, Translator.Translate("Desktop.ConfirmStop"), Program.Brand,
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes
                || server != owner) return;
            closeAfterStop = close;
            Stop();
        }

        void Stop()
        {
            stopping = true;
            online = mqtt = false;
            SetStatus("Desktop.Stopping");
            if (workspace != null) workspace.CloseAll();
            Disconnect();
        }

        public void Disconnect()
        {
            if (reader != null) reader.Stop();
            if (server != null) server.Stop();
        }

        void ServerExited(int code)
        {
            bool failed = !stopping && (code != 0 || workspace == null);
            StopReader();
            if (workspace != null) workspace.CloseAll();
            workspace = null;
            server = null;
            pending = null;
            online = mqtt = stopping = false;
            SetStatus("Desktop.Idle");
            if (closeAfterStop) Window.Close();
            else if (failed) Error("Desktop.StartFailed", settings.DataPath);
        }
    }
}
