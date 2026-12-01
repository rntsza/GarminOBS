using System;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (SelfTestRunner.TryHandle(args))
            return;

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        RunApplication();
    }

    static void RunApplication()
    {
        InterfaceText.Load();
        var state = new Session();
        using (var server = new OverlayServer(state))
        {
            if (!StartServer(server))
                return;

            using (var history = OpenHistory())
            {
                state.History = history;
                Application.Run(new MainForm(state));
            }
        }
    }

    static bool StartServer(OverlayServer server)
    {
        try
        {
            server.Start();
            return true;
        }
        catch (Exception error)
        {
            var text = InterfaceText.Current;
            MessageBox.Show(text.PortUnavailable(OverlayServer.Port, error.Message),
                text.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    static HistoryStore OpenHistory()
    {
        try
        {
            return HistoryStore.OpenPortable();
        }
        catch (Exception error)
        {
            var text = InterfaceText.Current;
            MessageBox.Show(text.HistoryOpenFailed(HistoryStore.DefaultPath, error.Message),
                text.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }
    }
}
