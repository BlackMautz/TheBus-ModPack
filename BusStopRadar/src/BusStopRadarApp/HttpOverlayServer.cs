using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BusStopRadarApp;

public sealed class HttpOverlayServer : IDisposable
{
    private readonly string _menuDir;
    private readonly int _port;
    private TcpListener _listener;
    private volatile bool _running;
    private volatile string _latestJson = "{\"inWorld\":false,\"clock\":\"Standby\",\"routeTitle\":\"Warte auf Tour...\",\"rows\":[]}";

    public HttpOverlayServer(string menuDir, int port = 38450)
    {
        _menuDir = menuDir;
        _port = port;
    }

    public void UpdateJson(string json)
    {
        if (!string.IsNullOrEmpty(json)) _latestJson = json;
    }

    public void Start()
    {
        try
        {
            _listener = new TcpListener(IPAddress.Any, _port);
            _listener.Start();
            _running = true;
            _ = Task.Run(AcceptLoop);
        }
        catch { }
    }

    private async Task AcceptLoop()
    {
        while (_running && _listener != null)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync();
                _ = Task.Run(() => HandleClient(client));
            }
            catch
            {
                if (!_running) break;
            }
        }
    }

    private void HandleClient(TcpClient client)
    {
        using (client)
        {
            try
            {
                client.ReceiveTimeout = 1500;
                client.SendTimeout = 3000;
                var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true);
                string reqLine = reader.ReadLine();
                if (string.IsNullOrEmpty(reqLine)) return;
                while (true)
                {
                    string h = reader.ReadLine();
                    if (string.IsNullOrEmpty(h)) break;
                }

                string[] parts = reqLine.Split(' ');
                string rawTarget = parts.Length >= 2 ? parts[1] : "/";
                string reqPath = rawTarget.Split('?')[0];
                try { reqPath = Uri.UnescapeDataString(reqPath); } catch { }

                string status = "200 OK";
                string contentType = "text/html; charset=utf-8";
                byte[] body;

                if (reqPath == "/api/stops")
                {
                    body = Encoding.UTF8.GetBytes(_latestJson);
                    contentType = "application/json; charset=utf-8";
                }
                else if (reqPath == "/custom.css")
                {
                    string cssPath = Path.Combine(_menuDir, "custom.css");
                    string txt = File.Exists(cssPath) ? File.ReadAllText(cssPath, Encoding.UTF8) : "";
                    body = Encoding.UTF8.GetBytes(txt);
                    contentType = "text/css; charset=utf-8";
                }
                else if (reqPath.StartsWith("/logos/", StringComparison.OrdinalIgnoreCase))
                {
                    string file = Path.GetFileName(reqPath);
                    string full = Path.Combine(_menuDir, "logos", file);
                    if (File.Exists(full))
                    {
                        body = File.ReadAllBytes(full);
                        contentType = Path.GetExtension(file).ToLowerInvariant() switch
                        {
                            ".svg" => "image/svg+xml",
                            ".png" => "image/png",
                            ".jpg" or ".jpeg" => "image/jpeg",
                            ".webp" => "image/webp",
                            _ => "application/octet-stream"
                        };
                    }
                    else
                    {
                        status = "404 Not Found";
                        contentType = "text/plain; charset=utf-8";
                        body = Encoding.UTF8.GetBytes("Not Found");
                    }
                }
                else if (reqPath.StartsWith("/sounds/", StringComparison.OrdinalIgnoreCase))
                {
                    string file = Path.GetFileName(reqPath);
                    string full = Path.Combine(_menuDir, "sounds", file);
                    if (File.Exists(full))
                    {
                        body = File.ReadAllBytes(full);
                        contentType = file.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ? "audio/mpeg" : "audio/wav";
                    }
                    else
                    {
                        status = "404 Not Found";
                        contentType = "text/plain; charset=utf-8";
                        body = Encoding.UTF8.GetBytes("Not Found");
                    }
                }
                else
                {
                    string htmlPath = Path.Combine(_menuDir, "overlay.html");
                    string html = File.Exists(htmlPath) ? File.ReadAllText(htmlPath, Encoding.UTF8) : "<html><body>overlay.html missing</body></html>";
                    body = Encoding.UTF8.GetBytes(html);
                    contentType = "text/html; charset=utf-8";
                }

                string hdr = $"HTTP/1.1 {status}\r\n" +
                             $"Content-Type: {contentType}\r\n" +
                             $"Content-Length: {body.Length}\r\n" +
                             "Cache-Control: no-store, no-cache, must-revalidate\r\n" +
                             "Access-Control-Allow-Origin: *\r\n" +
                             "Connection: close\r\n\r\n";
                byte[] hdrBytes = Encoding.ASCII.GetBytes(hdr);
                stream.Write(hdrBytes, 0, hdrBytes.Length);
                if (body.Length > 0) stream.Write(body, 0, body.Length);
                stream.Flush();
            }
            catch { }
        }
    }

    public void Dispose()
    {
        _running = false;
        try { _listener?.Stop(); } catch { }
    }
}
