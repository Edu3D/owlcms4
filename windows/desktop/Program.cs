using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using Microsoft.Web.WebView2.Core;

[assembly: AssemblyTitle("OWLCMS Edu3D")]
[assembly: AssemblyProduct("OWLCMS Edu3D")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace Edu3D
{
    internal static class Program
    {
        public const string Brand = "OWLCMS · Edu3D";

        public static Window View(string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".xaml"))
                return (Window)XamlReader.Load(stream);
        }

        public static void Activate(Window window)
        {
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
        }

        [STAThread]
        public static int Main()
        {
            bool first;
            // Each user session has one central launcher, even when the shortcut is double-clicked again.
            using (var activate = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\OWLCMS-Edu3D-Desktop", out first))
            {
                if (!first) { activate.Set(); return 0; }
                Translator.Load(Environment.GetEnvironmentVariable("EDU3D_LANGUAGE") ?? "es_ES");
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                foreach (var caption in Translator.Captions) app.Resources.Add(caption.Key, caption.Value);
                app.Resources.Add("Brand", Brand);
                try
                {
                    if (string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString()))
                        throw new InvalidOperationException();
                }
                catch (Exception)
                {
                    MessageBox.Show(Translator.Translate("Desktop.WebView") + "\nhttps://developer.microsoft.com/microsoft-edge/webview2/",
                        Brand, MessageBoxButton.OK, MessageBoxImage.Error);
                    return 2;
                }
                Directory.CreateDirectory(Settings.Root);
                var launcher = new Launcher();
                app.MainWindow = launcher.Window;
                var registration = ThreadPool.RegisterWaitForSingleObject(activate, delegate
                {
                    app.Dispatcher.BeginInvoke(new Action(delegate { Activate(launcher.Window); }));
                }, null, Timeout.Infinite, false);
                try { return app.Run(launcher.Window); }
                finally
                {
                    registration.Unregister(null);
                    launcher.Disconnect();
                }
            }
        }
    }
}
