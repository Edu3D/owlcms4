using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Edu3D
{
    internal static class DesktopChecks
    {
        static int count;

        static void Check(bool success, string message)
        {
            if (!success) throw new InvalidOperationException(message);
            count++;
        }

        static void CheckCatalog(string source, string views)
        {
            var routes = new HashSet<string>();
            foreach (var file in Directory.EnumerateFiles(source, "*.java", SearchOption.AllDirectories))
            {
                var java = File.ReadAllText(file);
                var route = Regex.Match(java, @"@Route\(\s*(?:value\s*=\s*)?""([^""]*)""");
                if (!route.Success && java.Contains("@Route(value = AdminView.ROUTE"))
                    route = Regex.Match(java, @"String ROUTE = ""([^""]*)""");
                if (route.Success) routes.Add(route.Groups[1].Value);
            }
            foreach (var page in Page.All)
                Check(routes.Contains(page.Route.Split('?')[0]), "Not a Vaadin route: " + page.Route);
            foreach (var view in new[] { "Launcher.xaml", "Screen.xaml" })
            {
                foreach (Match match in Regex.Matches(File.ReadAllText(Path.Combine(views, view)), @"\{DynamicResource ([^}]+)\}"))
                {
                    var key = match.Groups[1].Value;
                    Check(key == "Brand" || Translator.Captions.ContainsKey(key), "Missing translation: " + key);
                }
            }
        }

        static int Main(string[] args)
        {
            try { Run(args); return 0; }
            catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
        }

        static void Run(string[] args)
        {
            foreach (var name in new[] {"EDU3D_HTTP", "EDU3D_MQTT", "EDU3D_WS"})
                Environment.SetEnvironmentVariable(name, null);
            foreach (var locale in new[] { "es_ES", "en", "fr", "de", "pt", "zh_HANT", "unknown" })
            {
                Translator.Load(locale);
                foreach(var page in Page.All)
                    Check(!string.IsNullOrWhiteSpace(Translator.Translate(page.Key)), page.Key);
            }
            Translator.Load("es_ES");
            CheckCatalog(args[0], args[1]);
            Check(Translator.Translate("Announcer") == "Locutor", "regional language");
            Check(Page.All.Select(p => p.Route).Distinct().Count() == Page.All.Length, "routes");
            var demo = new Settings(true, "A", "M1", InputMode.Keyboard, "");
            var real = new Settings(false, "A", "", InputMode.None, "");
            Check(demo.DataPath != real.DataPath && demo.Mqtt == 18081 && real.Mqtt == 8081, "modes");
            Check(demo.Address(Page.Announcer).AbsoluteUri == "http://127.0.0.1:18080/lifting/announcer?fop=A&group=M1&refereeKeys=true", "rehearsal");
            Check(real.Address(Page.Announcer).AbsoluteUri == "http://127.0.0.1:8080/lifting/announcer?fop=A", "competition");
            Check(demo.Address(Page.Athlete).AbsoluteUri == "http://127.0.0.1:18080/displays/athleteFacingDecision?fop=A", "athlete");
            foreach (var page in Page.All)
            {
                var url = demo.Address(page);
                Check(demo.CanEmbed(url.AbsoluteUri) && !real.CanEmbed(url.AbsoluteUri), page.Key);
                Check(url.Query.Contains("refereeKeys") == (page == Page.Announcer), "opt-in announcer only");
            }
            foreach (var url in new[] {"about:blank", "blob:http://127.0.0.1:18080/a"})
                Check(demo.CanEmbed(url), url);
            foreach (var url in new[] {"file:///example", "javascript:void(0)", "http://127.0.0.1:18081/",
                    "http://127.0.0.1.example.org:18080/", "http://a@127.0.0.1:18080/",
                    "blob:https://example.org/a", "data:text/html,test", "https://example.org/"})
                Check(!demo.CanEmbed(url), url);
            Check(Settings.IsExternalLink("https://example.org/help") &&
                !Settings.IsExternalLink("file:///C:/test") && !Settings.IsExternalLink("https://127.0.0.1/"), "links");
            var special = new Settings(true, "A & B", "S+1 #2", InputMode.Keyboard, "");
            var address = special.Address(Page.Announcer).AbsoluteUri;
            Check(address.Contains("fop=A%20%26%20B&group=S%2B1%20%232&refereeKeys=true"), address);
            Check(special.ApplyKeyboard(address) == address, "duplicate parameter");
            Check(special.PlatformFrom(address) == "A & B", "toolbar platform");
            Check(special.PlatformFrom("http://127.0.0.1:18080/displays?fop=B+1") == "B 1", "change platform");
            Check(special.PlatformFrom("https://example.com/?fop=A") == "", "foreign platform");
            Check(!demo.CanEmbed("") && !demo.CanEmbed(null), "missing location");
            Check(!demo.ApplyKeyboard("https://example.org/lifting/announcer").Contains("refereeKeys"), "foreign site");
            Check(!real.ApplyKeyboard("http://127.0.0.1:8080/lifting/announcer").Contains("refereeKeys"), "disabled");
            const string stale = "http://127.0.0.1:18080/lifting/announcer?refereeKeys=true&fop=B&referee%4Beys=true#x";
            foreach (var input in new[] { InputMode.None, InputMode.Hotkeys, InputMode.Usb })
                Check(new Settings(true, "A", "", input, "4").ApplyKeyboard(stale)
                    == "http://127.0.0.1:18080/lifting/announcer?fop=B#x", "stale keyboard flag " + input);
            Check(demo.ApplyKeyboard(stale) == "http://127.0.0.1:18080/lifting/announcer?fop=B&refereeKeys=true#x", "single flag");
            Check(demo.ApplyKeyboard("http://127.0.0.1:18080/lifting/announcer?fop=A#x")
                .EndsWith("?fop=A&refereeKeys=true#x"), "preserve query and fragment");
            foreach (string value in new[] { "", "#", "A/B", "A+", "A\n1" })
            {
                try { new Settings(false, value, "", InputMode.None, ""); throw new Exception("platform " + value); }
                catch (ArgumentException e) { Check(e.Message == "Platform", "invalid platform"); }
            }
            Check(!demo.ApplyKeyboard("http://127.0.0.1:18080/lifting/announcer/passive").Contains("refereeKeys"), "passive");
            foreach (var accepted in new[] { "0", "7", "2 3 4", "5,8,1" })
            {
                var settings = new Settings(true, "A", "", InputMode.Usb, accepted);
                Check(settings.UsesReader && !settings.Address(Page.Announcer).Query.Contains("refereeKeys"), accepted);
            }
            foreach (var invalid in new[] { "", "7 1", "3 3 4", "0 1 2 3", "07", "-5", "1&2", "event4", "1\n", "../3" })
            {
                try { new Settings(false, "A", "", InputMode.Usb, invalid); throw new Exception(invalid); }
                catch (ArgumentException e) { Check(e.Message == "Desktop.Events", invalid); }
            }
            Environment.SetEnvironmentVariable("EDU3D_HTTP", "28088");
            Check(new Settings(false, "A", "", InputMode.None, "").Http == 28088, "port override");
            Check(new Settings(true, "A", "", InputMode.None, "").Http == 18080, "separate demo ports");
            foreach (string badPort in new[] { "28088", "-1", "0", "99999", "8081&exit" })
            {
                Environment.SetEnvironmentVariable("EDU3D_MQTT", badPort);
                try { new Settings(false, "A", "", InputMode.None, ""); throw new Exception(badPort); }
                catch (ArgumentException e) { Check(Translator.Captions.ContainsKey(e.Message), "invalid port"); }
            }
            Console.WriteLine("Desktop checks: " + count);
        }
    }
}
