using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

sealed class OverlayServer : IDisposable
{
    public const int Port = 17865;
    public const string Url = "http://127.0.0.1:17865/overlay";

    readonly Session session;
    readonly TcpListener listener = new TcpListener(IPAddress.Loopback, Port);
    readonly string overlayTemplate;
    readonly SemaphoreSlim clients = new SemaphoreSlim(16);
    volatile bool stopping;

    public OverlayServer(Session session)
    {
        this.session = session;
        using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("overlay.html"))
        using (var reader = new StreamReader(resource, Encoding.UTF8))
            overlayTemplate = reader.ReadToEnd();
    }

    public void Start()
    {
        listener.Start(16);
        Task.Run((Func<Task>)ListenAsync);
    }

    async Task ListenAsync()
    {
        while (!stopping)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(); }
            catch (SocketException) { break; }
            catch (ObjectDisposedException) { break; }

            if (clients.Wait(0))
                ThreadPool.QueueUserWorkItem(_ => Serve(client));
            else
                client.Close();
        }
    }

    void Serve(TcpClient client)
    {
        try
        {
            using (client)
            {
                client.ReceiveTimeout = 2000;
                client.SendTimeout = 2000;
                using (var stream = client.GetStream())
                    Reply(stream, stream);
            }
        }
        catch (IOException) { }
        catch (SocketException) { }
        finally { clients.Release(); }
    }

    internal void Reply(Stream input, Stream output)
    {
        var request = ReadRequest(input);
        if (request == null)
            return;

        var firstLine = request.Substring(0, request.IndexOf("\r\n", StringComparison.Ordinal));
        var fields = firstLine.Split(' ');
        if (fields.Length != 3 || fields[0] != "GET")
        {
            Send(output, "400 Bad Request", "text/plain", Encoding.UTF8.GetBytes("Bad request"));
            return;
        }

        var route = fields[1].Split('?')[0];
        if (route == "/overlay" || route == "/")
            Send(output, "200 OK", "text/html; charset=utf-8",
                Encoding.UTF8.GetBytes(InterfaceText.Current.ApplyOverlay(overlayTemplate)));
        else if (route == "/state")
            Send(output, "200 OK", "application/json; charset=utf-8",
                Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(session.Read())));
        else
            Send(output, "404 Not Found", "text/plain", Encoding.UTF8.GetBytes("Not found"));
    }

    static string ReadRequest(Stream stream)
    {
        var buffer = new byte[8192];
        var length = 0;
        var searchAt = 0;
        var deadline = Stopwatch.StartNew();
        while (length < buffer.Length && deadline.ElapsedMilliseconds < 2200)
        {
            var read = stream.Read(buffer, length, buffer.Length - length);
            if (read <= 0)
                return null;
            length += read;
            for (; searchAt + 3 < length; searchAt++)
            {
                if (buffer[searchAt] == 13 && buffer[searchAt + 1] == 10 &&
                    buffer[searchAt + 2] == 13 && buffer[searchAt + 3] == 10)
                    return Encoding.ASCII.GetString(buffer, 0, searchAt + 4);
            }
        }
        return null;
    }

    static void Send(Stream stream, string status, string type, byte[] bytes)
    {
        var header = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + type +
            "\r\nContent-Length: " + bytes.Length +
            "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n");
        stream.Write(header, 0, header.Length);
        stream.Write(bytes, 0, bytes.Length);
    }

    public void Dispose()
    {
        stopping = true;
        listener.Stop();
    }
}
