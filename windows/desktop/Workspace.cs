using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

namespace Edu3D
{
    // One environment per running server. All windows see the same OWLCMS session,
    // including windows opened by Vaadin with a named window.open() target.
    internal sealed class Workspace
    {
        public readonly Settings Settings;
        public readonly Window Launcher;
        public readonly Action Changed;
        readonly List<ScreenWindow> windows = new List<ScreenWindow>();
        Task<CoreWebView2Environment> environment;
        bool closed;

        public IEnumerable<ScreenWindow> Windows { get { return windows; } }

        public Workspace(Settings settings, Window launcher, Action changed)
        {
            Settings = settings;
            Launcher = launcher;
            Changed = changed;
        }

        public async void Open(Page[] pages)
        {
            var screens = await Task.WhenAll(pages.Select(p => Create(p, Settings.Address(p).AbsoluteUri)));
            if (closed) return;
            if (screens.Length == 2 && screens.All(s => s != null && !s.Closed))
            {
                ScreenWindow.Arrange(Launcher, screens[0].Window, screens[1].Window);
                Program.Activate(screens[0].Window);
            }
        }

        async Task<ScreenWindow> Create(Page page, string address)
        {
            if (closed) return null;
            ScreenWindow screen = null;
            try
            {
                if (environment == null || environment.IsFaulted)
                    environment = CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.Root, "webview", Settings.Profile));
                screen = new ScreenWindow(this, page);
                windows.Add(screen);
                screen.Window.Closed += delegate { windows.Remove(screen); Changed(); };
                screen.Window.Show();
                Changed();
                var ready = await environment;
                if (screen.Closed) return null;
                await screen.Initialize(ready, address);
                return screen.Closed ? null : screen;
            }
            catch (Exception)
            {
                if (screen != null && screen.Closed) return null;
                if (screen != null) screen.Window.Close();
                if (!closed) ShowError();
                return null;
            }
        }

        void ShowError()
        {
            Launcher.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (!closed) MessageBox.Show(Launcher, Translator.Translate("Desktop.StartFailed") + " · WebView2",
                    Program.Brand, MessageBoxButton.OK, MessageBoxImage.Error);
            }));
        }

        public async void NewWindow(object sender, CoreWebView2NewWindowRequestedEventArgs request)
        {
            request.Handled = true;
            if (closed) return;
            if (!Settings.CanEmbed(request.Uri))
            {
                External(request.Uri, request.IsUserInitiated);
                return;
            }
            // WebView2 requires the target to have the same environment and no prior navigation.
            using (var deferral = request.GetDeferral())
            {
                await Dispatcher.Yield();
                var screen = await Create(null, null);
                if (screen == null) return;
                try { request.NewWindow = screen.Core; }
                catch (InvalidOperationException) { screen.Window.Close(); }
                catch (COMException) { screen.Window.Close(); }
            }
        }

        public void External(string address, bool userInitiated)
        {
            if (!userInitiated || !Settings.IsExternalLink(address)) return;
            var url = new Uri(address);
            Launcher.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (closed || MessageBox.Show(Translator.Translate("Desktop.External") + "\n" + url.GetLeftPart(UriPartial.Authority),
                    Program.Brand, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                try { Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true }); }
                catch (Win32Exception) { MessageBox.Show(Translator.Translate("Error"), Program.Brand); }
            }));
        }

        public void Reload()
        {
            foreach (var screen in windows.ToArray()) screen.Reload();
        }

        public void CloseAll()
        {
            closed = true;
            foreach (var screen in windows.ToArray()) screen.Window.Close();
        }
    }
}
