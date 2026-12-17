using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Edu3D
{
    // One instance per child. Messages from a reader that belonged to a previous run
    // are ignored by its owner. No web view or network endpoint can issue process commands.
    internal sealed class Service
    {
        readonly Process process;
        readonly Dispatcher ui;
        readonly TaskCompletionSource<int> finished = new TaskCompletionSource<int>();
        public event Action<string> Message;
        public event Action<int> Exited;

        public Task<int> Finished { get { return finished.Task; } }

        public static int BusyPort(Settings settings)
        {
            var ports = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(p => p.Port).ToList();
            return new[] { settings.Http, settings.Mqtt, settings.WebSocket }.FirstOrDefault(ports.Contains);
        }

        public static Service Server(Settings settings)
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                settings.Rehearsal ? "/d /q /c Servidor.cmd ensayo desktop" : "/d /q /c Servidor.cmd competicion desktop");
            start.WorkingDirectory = Settings.ProgramDir;
            // Do not let inherited values change ports after the availability check.
            start.EnvironmentVariables["OWLCMS_LOCALE"] = Translator.Locale;
            start.EnvironmentVariables["EDU3D_HTTP"] = settings.Http.ToString(CultureInfo.InvariantCulture);
            start.EnvironmentVariables["EDU3D_MQTT"] = settings.Mqtt.ToString(CultureInfo.InvariantCulture);
            start.EnvironmentVariables["EDU3D_WS"] = settings.WebSocket.ToString(CultureInfo.InvariantCulture);
            return new Service(start);
        }

        public static Service Reader(Settings settings)
        {
            if (!settings.UsesReader) throw new InvalidOperationException();
            // The only arguments are validated event numbers or a literal. The FOP name
            // is data in the child's environment and is never interpreted by a shell.
            string args = settings.Input == InputMode.Hotkeys ? "F13" : string.Join(" ", settings.Events);
            var start = new ProcessStartInfo(Path.Combine(Settings.ProgramDir, "runtime", "bin", "java.exe"),
                "--enable-native-access=ALL-UNNAMED -cp classes;owlcms.jar app.owlcms.desktop.KeypadHost " + args);
            start.WorkingDirectory = Settings.ProgramDir;
            start.EnvironmentVariables["OWLCMS_KEYPAD_FOP"] = settings.Platform;
            start.EnvironmentVariables["OWLCMS_MQTTPORT"] = settings.Mqtt.ToString(CultureInfo.InvariantCulture);
            return new Service(start);
        }

        Service(ProcessStartInfo start)
        {
            ui = Dispatcher.CurrentDispatcher;
            start.UseShellExecute = false;
            start.CreateNoWindow = true;
            start.RedirectStandardInput = true;
            start.RedirectStandardOutput = true;
            start.RedirectStandardError = true;
            process = new Process { StartInfo = start, EnableRaisingEvents = true };
            process.OutputDataReceived += ReadLine;
            process.ErrorDataReceived += ReadLine;
            process.Exited += delegate
            {
                process.WaitForExit(); // drain both async output streams off the UI thread
                int code = process.ExitCode;
                ui.BeginInvoke(new Action(delegate
                {
                    finished.TrySetResult(code);
                    process.Dispose();
                    if (Exited != null) Exited(code);
                }));
            };
        }

        void ReadLine(object sender, DataReceivedEventArgs e)
        {
            string line = e.Data;
            if (line == null || !(line.StartsWith("OWLCMS-DESKTOP ", StringComparison.Ordinal)
                || line.StartsWith("READY ", StringComparison.Ordinal) || line.StartsWith("MQTT OFFLINE", StringComparison.Ordinal)
                || line.StartsWith("MQTT ONLINE", StringComparison.Ordinal))) return;
            ui.BeginInvoke(new Action(delegate { if (Message != null) Message(line); }));
        }

        public void Start()
        {
            try { process.Start(); }
            catch { process.Dispose(); finished.TrySetResult(-1); throw; }
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        public void Stop()
        {
            if (Finished.IsCompleted) return;
            try { process.StandardInput.Close(); }
            catch (IOException) { /* Already disconnected. */ }
            catch (InvalidOperationException) { /* Already exited. */ }
        }
    }
}
