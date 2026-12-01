using System;
using System.IO;
using System.Text;
using System.Threading;

static class SelfTestRunner
{
    public static bool TryHandle(string[] args)
    {
        if (args.Length == 2 && args[0] == "--history-self-test")
        {
            Environment.ExitCode = CaptureExitCode(args[1], () => RunHistoryTest(args[1]));
            return true;
        }

        if (args.Length == 2 && args[0] == "--portable-self-test")
        {
            Environment.ExitCode = CaptureExitCode(args[1], () => RunPortableTest(args[1]));
            return true;
        }

        if (Array.IndexOf(args, "--self-test") >= 0)
        {
            var state = new Session();
            using (var server = new OverlayServer(state))
                Environment.ExitCode = RunSelfTest(state, server) ? 0 : 1;
            return true;
        }

        return false;
    }

    static int CaptureExitCode(string artifactPath, Func<bool> test)
    {
        try
        {
            return test() ? 0 : 1;
        }
        catch (Exception error)
        {
            File.WriteAllText(artifactPath + ".error.txt", error.ToString());
            return 2;
        }
    }

    static bool RunPortableTest(string root)
    {
        Directory.CreateDirectory(root);
        var legacy = Path.Combine(root, "legado.sqlite3");
        var portable = Path.Combine(root, "historico.sqlite3");
        using (var history = new HistoryStore(legacy))
            history.Append("teste", "Forerunner 165", DateTimeOffset.Now, 0, 88, true, true);

        using (var source = new Sqlite(legacy))
        {
            source.Execute("PRAGMA wal_autocheckpoint = 0");
            source.Execute("UPDATE sessions SET context = 'Valorant' WHERE id = 'teste'");
            if (!File.Exists(legacy + "-wal")) return false;
            HistoryStore.CopyLegacyIfNeeded(portable, legacy);
            if (!File.Exists(portable) || !File.Exists(legacy)) return false;

            using (var history = new HistoryStore(portable))
            {
                var data = history.Sessions();
                if (data.Count != 1 || data[0].Context != "Valorant" || data[0].Max != 88)
                    return false;
                history.SetContext("teste", "Cópia portátil");
            }

            HistoryStore.CopyLegacyIfNeeded(portable, legacy);
            using (var copy = new HistoryStore(portable))
            using (var context = source.Prepare("SELECT context FROM sessions WHERE id = 'teste'"))
                return copy.Sessions()[0].Context == "Cópia portátil" &&
                    context.Next() && context.Text(0) == "Valorant";
        }
    }

    static bool RunHistoryTest(string path)
    {
        var model = new Session();
        using (var history = new HistoryStore(path))
        {
            model.History = history;
            var demo = model.Begin(true);
            model.Record(demo, 55);
            model.Stop();
            var real = model.Begin(false);
            model.Record(real, 84, "Forerunner 165");
            model.Record(real, 110, "Forerunner 165");
            Thread.Sleep(1050);
            model.Record(real, 90, "Forerunner 165");
            model.Stop();
            history.Append("interrupted", "Garmin BLE", new DateTimeOffset(2026, 12, 1, 1, 23, 45, TimeSpan.FromHours(-3)),
                0, 73, true, true);
        }

        using (var history = new HistoryStore(path))
        {
            var data = history.Sessions();
            if (data.Count != 2) return false;
            var saved = data.Find(item => item.Device == "Forerunner 165");
            var interrupted = data.Find(item => item.Id == "interrupted");
            if (saved == null || saved.Min != 84 || saved.Max != 110 || saved.Average != 87 ||
                saved.Count != 3 || saved.Status != "closed" || !saved.EndUtcMs.HasValue ||
                interrupted == null || interrupted.Status != "recovered" || interrupted.Start.Offset.TotalMinutes != -180)
                return false;

            history.SetContext(saved.Id, "Valorant; \"ranqueada\"");
            var readings = history.Latest(saved.Id);
            var csv = path + ".csv";
            history.Export(saved.Id, csv);
            var export = File.ReadAllText(csv);
            return readings.Count == 3 && readings[0].Bpm == 90 && readings[1].Bpm == 110 &&
                !readings[1].InAverage && export.Contains("\"Valorant; \"\"ranqueada\"\"\"") &&
                export.Contains("data_hora_utc") && history.Error == null;
        }
    }

    static bool RunSelfTest(Session state, OverlayServer server)
    {
        var owner = state.Begin(true);
        state.Record(owner, 80);
        state.Record(owner, 60);
        Thread.Sleep(1050);
        state.Record(owner, 100);
        var data = state.Read();
        if (data.bpm != 100 || data.min != 60 || data.avg != 90 || data.max != 100 ||
            data.seconds != 1 || !data.demo)
            return false;

        var response = TestRequest(server, "/state");
        if (!response.StartsWith("HTTP/1.1 200 OK") || !response.Contains("\"bpm\":100") ||
            !response.Contains("\"avg\":90") || !response.Contains("application/json"))
            return false;

        var html = TestRequest(server, "/overlay");
        if (!html.StartsWith("HTTP/1.1 200 OK") || !html.Contains("background:transparent") ||
            !html.Contains("requestAnimationFrame") || !TestRequest(server, "/missing").StartsWith("HTTP/1.1 404"))
            return false;

        state.Stop();
        state.Record(owner, 200);
        data = state.Read();
        if (data.bpm.HasValue || data.max != 100 || data.seconds != 1)
            return false;

        state.Begin(false);
        data = state.Read();
        return data.status == "searching" && !data.min.HasValue && data.seconds == 0;
    }

    static string TestRequest(OverlayServer server, string route)
    {
        using (var request = new MemoryStream(Encoding.ASCII.GetBytes("GET " + route + " HTTP/1.1\r\nHost: localhost\r\n\r\n")))
        using (var response = new MemoryStream())
        {
            server.Reply(request, response);
            return Encoding.UTF8.GetString(response.ToArray());
        }
    }
}
