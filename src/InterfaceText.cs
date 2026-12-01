using System;
using System.Globalization;
using System.IO;

sealed class InterfaceText
{
    public const string Portuguese = "pt";
    public const string English = "en";
    public const string PreferenceFileName = "language.txt";

    static InterfaceText current;
    string code;

    InterfaceText(string code)
    {
        this.code = code;
    }

    public static InterfaceText Current
    {
        get
        {
            if (current == null)
                current = new InterfaceText(Resolve());
            return current;
        }
    }

    public static void Load()
    {
        if (current == null)
            current = new InterfaceText(Resolve());
    }

    public event Action Changed;

    public bool IsPortuguese { get { return code == Portuguese; } }

    public string AppName { get { return "Garmin OBS"; } }

    public void Use(string language)
    {
        if (language != Portuguese && language != English)
            return;
        if (code == language)
            return;
        code = language;
        TryPersist();
        var changed = Changed;
        if (changed != null)
            changed();
    }

    public string PortUnavailable(int port, string detail)
    {
        return String.Format(Pick(
            "A porta local {0} está indisponível. Feche a outra instância do Garmin OBS e tente novamente.\n\n{1}",
            "Local port {0} is unavailable. Close the other Garmin OBS instance and try again.\n\n{1}"),
            port, detail);
    }

    public string HistoryOpenFailed(string path, string detail)
    {
        return String.Format(Pick(
            "Não foi possível abrir o histórico na pasta do Garmin OBS.\n\n{0}\n\n{1}",
            "Could not open history in the Garmin OBS folder.\n\n{0}\n\n{1}"),
            path, detail);
    }

    public string NewerHistoryDatabase
    {
        get
        {
            return Pick(
                "Este histórico foi criado por uma versão mais recente do Garmin OBS.",
                "This history was created by a newer version of Garmin OBS.");
        }
    }

    public string DatabaseUnavailable { get { return Pick("Banco indisponível.", "Database unavailable."); } }

    public string HistoryButton { get { return Pick("Histórico", "History"); } }

    public string WaitingToStart { get { return Pick("Aguardando início", "Waiting to start"); } }

    public string BpmReading(string value) { return value + " BPM"; }

    public string SessionStats(string minimum, string average, string maximum, int minutes, int seconds)
    {
        return String.Format(Pick(
            "Mín {0}    Média {1}    Máx {2}    Tempo {3:00}:{4:00}",
            "Min {0}    Avg {1}    Max {2}    Time {3:00}:{4:00}"),
            minimum, average, maximum, minutes, seconds);
    }

    public string Connect { get { return Pick("Conectar Garmin", "Connect Garmin"); } }

    public string Demo { get { return Pick("Demonstração", "Demo"); } }

    public string Stop { get { return Pick("Parar", "Stop"); } }

    public string BrowserSourceUrl { get { return Pick("URL da fonte Navegador no OBS", "OBS Browser source URL"); } }

    public string Copy { get { return Pick("Copiar", "Copy"); } }

    public string Preview { get { return Pick("Prévia", "Preview"); } }

    public string HistoryUnavailable { get { return Pick("Histórico indisponível", "History unavailable"); } }

    public string HistoryQueueFull
    {
        get
        {
            return Pick(
                "A fila do histórico está cheia. Algumas leituras não foram gravadas.",
                "The history queue is full. Some readings were not saved.");
        }
    }

    public string HistorySaveFailed(string detail)
    {
        return String.Format(Pick("Falha ao salvar histórico: {0}", "Failed to save history: {0}"), detail);
    }

    public string CaptureStatus(string status)
    {
        switch (status)
        {
            case "demo": return Pick("Demonstração • dados simulados", "Demo • simulated data");
            case "live": return Pick("Garmin conectado • recebendo frequência cardíaca", "Garmin connected • receiving heart rate");
            case "connecting": return Pick("Garmin encontrado • conectando", "Garmin found • connecting");
            case "reconnecting": return Pick("Sinal interrompido • tentando reconectar", "Signal lost • trying to reconnect");
            case "searching": return Pick("Buscando Garmin • ative a transmissão no relógio", "Searching for Garmin • turn on broadcast on the watch");
            case "unavailable": return Pick("Bluetooth indisponível • verifique o Bluetooth do Windows", "Bluetooth unavailable • check Windows Bluetooth");
            case "error": return Pick("Falha na captura • tente conectar novamente", "Capture failed • try connecting again");
            default: return Pick("Parado • ative a transmissão de frequência cardíaca no Garmin", "Stopped • turn on heart-rate broadcast on the Garmin");
        }
    }

    public string HistoryTitle { get { return Pick("Garmin OBS · Histórico", "Garmin OBS · History"); } }

    public string Filter { get { return Pick("Filtrar", "Filter"); } }

    public string Refresh { get { return Pick("Atualizar", "Refresh"); } }

    public string OpenDatabaseFolder { get { return Pick("Abrir pasta do banco", "Open database folder"); } }

    public string ColumnStart { get { return Pick("Início", "Start"); } }

    public string ColumnContext { get { return Pick("Contexto", "Context"); } }

    public string ColumnDuration { get { return Pick("Duração", "Duration"); } }

    public string ColumnMinimum { get { return Pick("Mín", "Min"); } }

    public string ColumnAverage { get { return Pick("Média", "Avg"); } }

    public string ColumnMaximum { get { return Pick("Máx", "Max"); } }

    public string ColumnReadings { get { return Pick("Leituras", "Readings"); } }

    public string ColumnSituation { get { return Pick("Situação", "Status"); } }

    public string ColumnDevice { get { return Pick("Dispositivo", "Device"); } }

    public string SessionContext { get { return Pick("Contexto da sessão", "Session context"); } }

    public string SaveContext { get { return Pick("Salvar contexto", "Save context"); } }

    public string ExportCsv { get { return Pick("Exportar sessão em CSV", "Export session as CSV"); } }

    public string ColumnLocalTime { get { return Pick("Data e hora local", "Local date and time"); } }

    public string ColumnBpm { get { return "BPM"; } }

    public string ColumnElapsed { get { return Pick("Tempo na sessão", "Session time"); } }

    public string LoadingSessions { get { return Pick("Carregando sessões…", "Loading sessions…"); } }

    public string LoadingReadings { get { return Pick("Carregando leituras…", "Loading readings…"); } }

    public string NoSessions { get { return Pick("Nenhuma sessão salva.", "No saved sessions."); } }

    public string NoFilterMatch { get { return Pick("Nenhuma sessão corresponde ao filtro.", "No session matches the filter."); } }

    public string LatestReadings(int shown, long total)
    {
        return String.Format(Pick(
            "Últimas {0} de {1} leituras. O CSV inclui todas.",
            "Latest {0} of {1} readings. The CSV includes all of them."),
            shown, total);
    }

    public string SavedReadings(int count)
    {
        return String.Format(Pick("{0} leituras salvas", "{0} saved readings"), count);
    }

    public string ChooseCsvExtension { get { return Pick("Escolha um arquivo com extensão .csv.", "Choose a file with the .csv extension."); } }

    public string CsvExported { get { return Pick("CSV exportado.", "CSV exported."); } }

    public string CsvFileFilter { get { return Pick("Arquivo CSV (*.csv)|*.csv", "CSV file (*.csv)|*.csv"); } }

    public string Situation(string status)
    {
        if (status == "open")
            return Pick("Em curso", "In progress");
        if (status == "recovered")
            return Pick("Interrompida", "Interrupted");
        return Pick("Encerrada", "Closed");
    }

    public string SessionTimestamp(DateTimeOffset value)
    {
        return value.ToString(Pick("dd/MM/yyyy HH:mm:ss", "yyyy-MM-dd HH:mm:ss"), CultureInfo.InvariantCulture);
    }

    public string ReadingTimestamp(DateTimeOffset value)
    {
        return value.ToString(Pick("dd/MM/yyyy HH:mm:ss.fff zzz", "yyyy-MM-dd HH:mm:ss.fff zzz"), CultureInfo.InvariantCulture);
    }

    public string ApplyOverlay(string template)
    {
        return template
            .Replace("{{html-lang}}", Pick("pt-BR", "en"))
            .Replace("{{app-name}}", AppName)
            .Replace("{{aria-heart}}", Pick("Frequência cardíaca", "Heart rate"))
            .Replace("{{aria-trace}}", Pick("Traçado ilustrativo da frequência cardíaca", "Illustrative heart-rate trace"))
            .Replace("{{label-min}}", Pick("Mínimo", "Minimum"))
            .Replace("{{label-avg}}", Pick("Média", "Average"))
            .Replace("{{label-max}}", Pick("Máximo", "Maximum"))
            .Replace("{{label-time}}", Pick("Tempo", "Time"))
            .Replace("{{status-idle}}", Pick("Aguardando", "Waiting"))
            .Replace("{{status-searching}}", Pick("Buscando", "Searching"))
            .Replace("{{status-connecting}}", Pick("Conectando", "Connecting"))
            .Replace("{{status-live}}", Pick("Ao vivo", "Live"))
            .Replace("{{status-demo}}", Pick("Demonstração", "Demo"))
            .Replace("{{status-reconnecting}}", Pick("Reconectando", "Reconnecting"))
            .Replace("{{status-unavailable}}", Pick("Sem Bluetooth", "No Bluetooth"))
            .Replace("{{status-error}}", Pick("Falha na leitura", "Read failed"))
            .Replace("{{status-offline}}", Pick("Abra o Garmin OBS", "Open Garmin OBS"));
    }

    string Pick(string portuguese, string english)
    {
        return IsPortuguese ? portuguese : english;
    }

    static string Resolve()
    {
        try
        {
            if (File.Exists(PreferencePath))
            {
                var saved = File.ReadAllText(PreferencePath).Trim();
                if (String.Equals(saved, Portuguese, StringComparison.OrdinalIgnoreCase))
                    return Portuguese;
                if (String.Equals(saved, English, StringComparison.OrdinalIgnoreCase))
                    return English;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        var culture = CultureInfo.CurrentUICulture;
        var name = culture == null ? "" : culture.Name;
        if (name.StartsWith(Portuguese, StringComparison.OrdinalIgnoreCase))
            return Portuguese;
        return English;
    }

    void TryPersist()
    {
        try
        {
            File.WriteAllText(PreferencePath, code);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    static string PreferencePath
    {
        get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, PreferenceFileName); }
    }
}
