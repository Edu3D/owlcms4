using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;
using Monitor = System.Windows.Forms.Screen;

namespace Edu3D
{
    internal sealed class ScreenWindow
    {
        public readonly Window Window = Program.View("Screen");
        public readonly string Icon;
        public string Title { get; private set; }
        public bool Closed { get; private set; }
        public CoreWebView2 Core { get; private set; }
        readonly Workspace workspace;
        readonly WebView2 web = new WebView2();
        readonly string initialTitle;
        readonly string profile;
        WindowState previous;
        bool full;

        public ScreenWindow(Workspace workspace, Page page)
        {
            this.workspace = workspace;
            var settings = workspace.Settings;
            Icon = page == null ? "\uE8B4" : page.Icon;
            initialTitle = page == null ? Program.Brand : Translator.Translate(page.Key);
            SetTitle(initialTitle);
            profile = Translator.Translate(settings.Rehearsal ? "Desktop.Rehearsal" : "Competition");
            Get<TextBlock>("Context").Text = profile;
            Get<Button>("Full").ToolTip = Translator.Translate("Desktop.Fullscreen") + "  ·  F11";
            Window.Width = Math.Min(Window.Width, SystemParameters.WorkArea.Width);
            Window.Height = Math.Min(Window.Height, SystemParameters.WorkArea.Height);
            Get<ContentControl>("Container").Content = web;
            Get<Button>("Launcher").Click += delegate { Program.Activate(workspace.Launcher); };
            Get<Button>("Back").Click += delegate { if (Core != null && Core.CanGoBack) Core.GoBack(); };
            Get<Button>("Reload").Click += delegate { Reload(); };
            Get<Button>("Print").Click += delegate { if (Core != null) Core.ShowPrintUI(); };
            Get<Button>("Monitor").Click += delegate { NextMonitor(); };
            Get<Button>("Full").Click += delegate { Fullscreen(!full); };
            Window.Activated += delegate { Get<Button>("Monitor").IsEnabled = Monitor.AllScreens.Length > 1; };
            Window.PreviewKeyDown += OnKey;
            Window.Closed += delegate
            {
                Closed = true;
                Core = null;
                web.Dispose();
            };
        }

        T Get<T>(string name) { return (T)Window.FindName(name); }

        public async Task Initialize(CoreWebView2Environment environment, string address)
        {
            await web.EnsureCoreWebView2Async(environment);
            if (Closed) return;
            Core = web.CoreWebView2;
            Core.Settings.IsWebMessageEnabled = false;
            Core.Settings.AreHostObjectsAllowed = false;
            Core.Settings.IsPasswordAutosaveEnabled = false;
            Core.Settings.IsGeneralAutofillEnabled = false;
            Core.Settings.AreDevToolsEnabled = false;
            Core.NewWindowRequested += workspace.NewWindow;
            Core.WindowCloseRequested += delegate { Post(Window.Close); };
            Core.NavigationStarting += Navigate;
            Core.DownloadStarting += Download;
            Core.SourceChanged += delegate { if (!Closed) ShowContext(); };
            Core.HistoryChanged += delegate { if (!Closed) Get<Button>("Back").IsEnabled = Core.CanGoBack; };
            Core.DocumentTitleChanged += delegate
            {
                if (Closed) return;
                var title = Core.DocumentTitle;
                SetTitle(string.IsNullOrWhiteSpace(title) || title.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    || title == "about:blank" ? initialTitle : title);
            };
            Core.ContainsFullScreenElementChanged += delegate { if (!Closed) Fullscreen(Core.ContainsFullScreenElement); };
            Core.NavigationCompleted += delegate(object sender, CoreWebView2NavigationCompletedEventArgs args)
            {
                if (Closed || args.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled) return;
                Get<StackPanel>("Loading").Visibility = Visibility.Collapsed;
                if (args.IsSuccess && Window.IsActive) web.Focus();
            };
            Core.ProcessFailed += delegate(object sender, CoreWebView2ProcessFailedEventArgs args)
            {
                if (args.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited) Post(Window.Close);
                else if (args.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) Post(Reload);
            };
            if (address != null) Core.Navigate(address);
        }

        void ShowContext()
        {
            string platform = workspace.Settings.PlatformFrom(Core.Source);
            Get<TextBlock>("Context").Text = profile + (platform.Length == 0 ? "" :
                "   ·   " + Translator.Translate("Platform") + " " + platform);
        }

        async void Download(object sender, CoreWebView2DownloadStartingEventArgs args)
        {
            // Return to WebView2 before entering the native dialog's message loop.
            // A cancellation (including closing a view) must never save to an implicit path.
            using (var deferral = args.GetDeferral())
            {
                args.Handled = true;
                args.Cancel = true;
                await Dispatcher.Yield();
                if (Closed) return;
                try
                {
                    var operation = args.DownloadOperation;
                    if (!workspace.Settings.CanEmbed(operation.Uri)) return;
                    var folder = Path.Combine(workspace.Settings.DataPath, "exportaciones");
                    Directory.CreateDirectory(folder);
                    var dialog = new SaveFileDialog {
                        Title = Translator.Translate("Save") + " · " + Program.Brand,
                        FileName = Path.GetFileName(args.ResultFilePath),
                        InitialDirectory = folder,
                        DefaultExt = Path.GetExtension(args.ResultFilePath),
                        OverwritePrompt = true,
                        RestoreDirectory = true
                    };
                    if (dialog.ShowDialog(Window) != true || Closed) return;
                    args.ResultFilePath = dialog.FileName;
                    operation.StateChanged += delegate
                    {
                        if (Closed || operation.State == CoreWebView2DownloadState.InProgress) return;
                        if (operation.State == CoreWebView2DownloadState.Completed)
                            Get<TextBlock>("Context").Text = Translator.Translate("Crud.Saved") + " · " + Path.GetFileName(dialog.FileName);
                        else if (operation.InterruptReason != CoreWebView2DownloadInterruptReason.UserCanceled)
                            Post(DownloadError);
                    };
                    args.Cancel = false;
                }
                catch (Exception) { if (!Closed) Post(DownloadError); }
            }
        }

        void DownloadError()
        {
            MessageBox.Show(Window, Translator.Translate("Download.failed"), Program.Brand,
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        void SetTitle(string title)
        {
            Title = title;
            Window.Title = title == Program.Brand ? title : title + "  ·  " + Program.Brand;
            workspace.Changed();
        }

        void Post(Action action)
        {
            Window.Dispatcher.BeginInvoke(new Action(delegate { if (!Closed) action(); }));
        }

        void Navigate(object sender, CoreWebView2NavigationStartingEventArgs args)
        {
            if (!workspace.Settings.CanEmbed(args.Uri))
            {
                args.Cancel = true;
                workspace.External(args.Uri, args.IsUserInitiated);
                return;
            }
            var adjusted = workspace.Settings.ApplyKeyboard(args.Uri);
            if (adjusted == args.Uri) return;
            args.Cancel = true;
            Post(delegate { Core.Navigate(adjusted); });
        }

        public void Reload()
        {
            if (!Closed && Core != null) Core.Reload();
        }

        void OnKey(object sender, KeyEventArgs key)
        {
            if (key.Key != Key.F11 && !(full && key.Key == Key.Escape)) return;
            key.Handled = true;
            if (!key.IsRepeat) Post(delegate { Fullscreen(!full); });
        }

        void Fullscreen(bool enter)
        {
            if (enter == full) return;
            full = enter;
            Get<Border>("Toolbar").Visibility = enter ? Visibility.Collapsed : Visibility.Visible;
            if (enter)
            {
                previous = Window.WindowState;
                Window.WindowState = WindowState.Normal;
                Window.WindowStyle = WindowStyle.None;
                Window.ResizeMode = ResizeMode.NoResize;
                Window.WindowState = WindowState.Maximized;
            }
            else
            {
                Window.WindowState = WindowState.Normal;
                Window.WindowStyle = WindowStyle.SingleBorderWindow;
                Window.ResizeMode = ResizeMode.CanResize;
                Window.WindowState = previous;
            }
            web.Focus();
        }

        // Monitor coordinates and Win32 placement both use physical pixels, including
        // screens with negative origins and monitors with different DPI settings.
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr handle, IntPtr after, int x, int y, int width, int height, uint flags);

        static Monitor Current(Window window)
        {
            return Monitor.FromHandle(new WindowInteropHelper(window).Handle);
        }

        static void Place(Window window, Monitor monitor, int half)
        {
            var area = monitor.WorkingArea;
            int width = half == 0 ? area.Width : area.Width / 2;
            int x = half == 1 ? area.Right - width : area.Left;
            window.WindowState = WindowState.Normal;
            const uint keepZOrderAndFocus = 0x0004 | 0x0010;
            SetWindowPos(new WindowInteropHelper(window).Handle, IntPtr.Zero, x, area.Top, width, area.Height, keepZOrderAndFocus);
        }

        void NextMonitor()
        {
            var monitors = Monitor.AllScreens;
            var current = Array.IndexOf(monitors, Current(Window));
            if (monitors.Length > 1) Place(Window, monitors[(current + 1) % monitors.Length], 0);
        }

        public static void Arrange(Window launcher, Window announcer, Window athlete)
        {
            var primary = Current(launcher);
            var secondary = Monitor.AllScreens.FirstOrDefault(m => !m.Equals(primary));
            Place(announcer, primary, secondary == null ? -1 : 0);
            Place(athlete, secondary ?? primary, secondary == null ? 1 : 0);
        }
    }
}
