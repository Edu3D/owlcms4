using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace Edu3D
{
    internal enum InputMode { None, Keyboard, Usb, Hotkeys }

    internal sealed class Page
    {
        public readonly string Key;
        public readonly string Route;
        public readonly string Icon;
        public readonly bool Platform;

        public Page(string key, string route, string icon, bool platform = false)
        {
            Key = key;
            Route = route;
            Icon = icon;
            Platform = platform;
        }

        public static readonly Page Announcer = new Page("Announcer", "lifting/announcer", "\uE720", true);
        public static readonly Page Athlete = new Page("RefereeDecisions", "displays/athleteFacingDecision", "\uE7F5", true);
        public static readonly Page Home = new Page("Home", "", "\uE80F");
        // Common tasks have direct shortcuts. Each original section also remains accessible
        // so that permissions, feature switches and new screens stay under OWLCMS' control.
        public static readonly Page[] All = {
            new Page("Preparation", "preparation", "\uE9D5"),
            new Page("WeighIn", "preparation/weighin", "\uE9D2"),
            new Page("ShortTitle.Lifting", "lifting", "\uE7C1", true),
            Announcer, Athlete,
            new Page("Desktop.Attempt", "displays/athleteFacingAttempt", "\uE7F4", true),
            new Page("Timekeeper", "lifting/timekeeper", "\uE916", true),
            new Page("Marshall", "lifting/marshall", "\uE8FD", true),
            new Page("StartDisplays", "displays", "\uE7F8", true),
            new Page("DisplayParameters.PublicDisplay", "displays/publicScoreboard?currentAttempt=false", "\uE7F4", true),
            new Page("Jury_Keypad", "jurykeypad", "\uE75F", true),
            new Page("Results", "results", "\uE9F9"),
            new Page("Registration", "preparation/athletes", "\uE716"),
            new Page("Documents.Title", "preparation/documents", "\uE8A5"),
            new Page("TechnicalOfficials", "preparation/officials", "\uE77B"),
            new Page("Referees_Jury", "mobile/refjury", "\uE8F2", true),
            new Page("JuryScoreboard.Title", "displays/juryScoreboard", "\uE7F4", true),
            new Page("TestButtons.Title", "lifting/testing", "\uE7FC", true),
            new Page("PlatesCollarBarbell", "lifting/tc", "\uE9D2", true),
            new Page("AttemptBoard", "displays/attemptBoard", "\uE7F4", true),
            new Page("PublicMsg.Medals", "lifting/medalCeremony", "\uE735", true),
            new Page("VideoStreaming", "video", "\uE714", true),
            new Page("Admin.Title", "admin", "\uE713"), Home
        };
    }

    internal sealed class Settings
    {
        public static readonly string Install = AppDomain.CurrentDomain.BaseDirectory;
        public static readonly string ProgramDir = Path.Combine(Install, "programa");
        public static readonly string Root = Path.Combine(
            Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OWLCMS-Edu3D-Escritorio");

        public readonly bool Rehearsal;
        public readonly InputMode Input;
        public readonly string Platform;
        public readonly string Group;
        public readonly string[] Events;
        public readonly int Http;
        public readonly int Mqtt;
        public readonly int WebSocket;
        public readonly Uri Origin;
        public string Profile { get { return Rehearsal ? "ensayo" : "datos"; } }
        public string DataPath { get { return Path.Combine(Root, Profile); } }
        public bool UsesReader { get { return Input == InputMode.Usb || Input == InputMode.Hotkeys; } }

        public Settings(bool rehearsal, string platform, string group, InputMode input, string events)
        {
            Rehearsal = rehearsal;
            Input = input;
            Platform = platform.Trim();
            Group = group.Trim();
            if (Platform.Length == 0 || Regex.IsMatch(Platform, @"[+#/\p{Cc}]"))
                throw new ArgumentException("Platform");
            if (Group.Any(char.IsControl)) throw new ArgumentException("Group");
            Events = events.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (input == InputMode.Usb && ((Events.Length != 1 && Events.Length != 3)
                || Events.Any(n => !Regex.IsMatch(n, @"\A(0|[1-9][0-9]{0,4})\z"))
                || Events.Distinct().Count() != Events.Length))
                throw new ArgumentException("Desktop.Events");
            Http = rehearsal ? 18080 : Port("EDU3D_HTTP", 8080);
            Mqtt = rehearsal ? 18081 : Port("EDU3D_MQTT", 8081);
            WebSocket = rehearsal ? 19090 : Port("EDU3D_WS", 9090);
            if (new[] { Http, Mqtt, WebSocket }.Distinct().Count() != 3)
                throw new ArgumentException("Desktop.Busy");
            Origin = new Uri("http://127.0.0.1:" + Http + "/");
        }

        static int Port(string name, int fallback)
        {
            var setting = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(setting)) return fallback;
            int value;
            if (!int.TryParse(setting, out value) || value < 1 || value > 65535)
                throw new ArgumentException("Admin.Server");
            return value;
        }

        public Uri Address(Page page)
        {
            var url = new Uri(Origin, page.Route).AbsoluteUri;
            if (page.Platform) url = AddParameter(url, "fop", Platform);
            if (page == Page.Announcer && Group.Length != 0) url = AddParameter(url, "group", Group);
            return new Uri(ApplyKeyboard(url));
        }

        static string AddParameter(string url, string key, string value)
        {
            var pos = url.IndexOf('#');
            var path = pos < 0 ? url : url.Substring(0, pos);
            return path + (path.Contains("?") ? "&" : "?") + key + "=" + Uri.EscapeDataString(value)
                + (pos < 0 ? "" : url.Substring(pos));
        }

        // The launcher owns the input mode, even for an old link opened from the lifting menu.
        // Keep the platform, group and fragment as-is and avoid a second navigation when correct.
        public string ApplyKeyboard(string url)
        {
            Uri target;
            if (!Uri.TryCreate(url, UriKind.Absolute, out target) || !IsLocal(target)
                || target.AbsolutePath.TrimEnd('/') != "/lifting/announcer")
                return url;
            var args = target.Query.TrimStart('?').Split(new[] {'&'}, StringSplitOptions.RemoveEmptyEntries);
            var kept = args.Where(p => WebUtility.UrlDecode(p.Split('=')[0]) != "refereeKeys").ToList();
            bool keyboard = Input == InputMode.Keyboard;
            if (kept.Count == args.Length) return keyboard ? AddParameter(url, "refereeKeys", "true") : url;
            if (keyboard && kept.Count + 1 == args.Length && args.Contains("refereeKeys=true")) return url;
            if (keyboard) kept.Add("refereeKeys=true");
            return target.GetLeftPart(UriPartial.Path) + (kept.Count == 0 ? "" : "?" + string.Join("&", kept)) + target.Fragment;
        }

        public bool IsLocal(Uri uri)
        {
            return uri.Scheme == Origin.Scheme && uri.Host == Origin.Host &&
                uri.Port == Http && uri.UserInfo.Length == 0;
        }

        public bool CanEmbed(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            if (url == "about:blank") return true;
            Uri target;
            var inner = url.StartsWith("blob:", StringComparison.Ordinal) ? url.Substring(5) : url;
            return Uri.TryCreate(inner, UriKind.Absolute, out target) && IsLocal(target);
        }

        public string PlatformFrom(string address)
        {
            Uri target;
            if (!Uri.TryCreate(address, UriKind.Absolute, out target) || !IsLocal(target)) return "";
            var pair = target.Query.TrimStart('?').Split('&').FirstOrDefault(p => p.StartsWith("fop=", StringComparison.Ordinal));
            if (pair == null) return "";
            var platform = WebUtility.UrlDecode(pair.Substring(4));
            return platform.Any(char.IsControl) ? "" : platform;
        }

        public static bool IsExternalLink(string url)
        {
            Uri uri;
            return Uri.TryCreate(url, UriKind.Absolute, out uri) && uri.Scheme == Uri.UriSchemeHttps
                && uri.UserInfo.Length == 0 && !uri.IsLoopback && !string.IsNullOrEmpty(uri.Host);
        }
    }
}
