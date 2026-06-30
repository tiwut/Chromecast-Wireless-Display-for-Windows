using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ChromecastManager
{
    public class LocalHttpServer : IDisposable
    {
        private TcpListener? _listener;
        private string? _localIp;
        private int _port;
        private bool _isRunning;
        private bool _isCastingScreen;
        private System.Drawing.Rectangle _screenBounds;
        private byte[]? _currentFrame;
        private readonly object _frameLock = new object();
        private CancellationTokenSource? _captureCts;

        public string? Url => _isRunning ? $"http://{_localIp}:{_port}/screen" : null;

        public void StartScreenCast(System.Drawing.Rectangle bounds, string targetIp)
        {
            Stop();
            _isCastingScreen = true;
            _screenBounds = bounds;
            _localIp = GetLocalIpAddress(targetIp);
            
            _listener = new TcpListener(IPAddress.Parse(_localIp), 0);
            _listener.Start();
            _port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _isRunning = true;
            
            _captureCts = new CancellationTokenSource();
            _ = Task.Run(() => CaptureLoopAsync(_captureCts.Token));
            _ = Task.Run(ListenAsync);
        }

        public void Stop()
        {
            _isRunning = false;
            _isCastingScreen = false;
            _captureCts?.Cancel();
            _captureCts = null;
            if (_listener != null)
            {
                try { _listener.Stop(); } catch { }
                _listener = null;
            }
        }

        private async Task CaptureLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested && _isCastingScreen)
            {
                try
                {
                    byte[] frameBytes = CaptureScreen(_screenBounds);
                    lock (_frameLock)
                    {
                        _currentFrame = frameBytes;
                    }
                }
                catch { }
                await Task.Delay(50, token);
            }
        }

        private byte[] CaptureScreen(System.Drawing.Rectangle bounds)
        {
            using (var bitmap = new System.Drawing.Bitmap(bounds.Width, bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
                {
                    graphics.CopyFromScreen(bounds.X, bounds.Y, 0, 0, new System.Drawing.Size(bounds.Width, bounds.Height), System.Drawing.CopyPixelOperation.SourceCopy);
                }
                using (var ms = new MemoryStream())
                {
                    bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
                    return ms.ToArray();
                }
            }
        }

        private async Task ListenAsync()
        {
            while (_isRunning && _listener != null)
            {
                try
                {
                    var client = await _listener.AcceptTcpClientAsync();
                    _ = Task.Run(() => ProcessClientAsync(client));
                }
                catch
                {
                    break;
                }
            }
        }

        private async Task ProcessClientAsync(TcpClient client)
        {
            using (client)
            using (var stream = client.GetStream())
            {
                try
                {
                    var reader = new StreamReader(stream, Encoding.UTF8);
                    string? requestLine = await reader.ReadLineAsync();
                    if (string.IsNullOrEmpty(requestLine)) return;

                    string[] parts = requestLine.Split(' ');
                    if (parts.Length < 2 || parts[0] != "GET")
                    {
                        await SendResponseAsync(stream, 405, "Method Not Allowed", "text/plain", Encoding.UTF8.GetBytes("Method Not Allowed"));
                        return;
                    }

                    string path = parts[1];
                    if (path.Contains("?"))
                    {
                        path = path.Split('?')[0];
                    }

                    if (path == "/screen")
                    {
                        var html = @"<!DOCTYPE html>
<html>
<head>
    <style>
        body, html { margin:0; padding:0; overflow:hidden; background:black; width:100%; height:100%; }
        img { width:100%; height:100%; object-fit:contain; }
    </style>
</head>
<body>
    <img id='screen' src='/frame'/>
    <script>
        var img = document.getElementById('screen');
        function refresh() {
            img.src = '/frame?t=' + new Date().getTime();
        }
        setInterval(refresh, 50);
    </script>
</body>
</html>";
                        await SendResponseAsync(stream, 200, "OK", "text/html", Encoding.UTF8.GetBytes(html));
                        return;
                    }

                    if (path == "/frame")
                    {
                        byte[]? frame;
                        lock (_frameLock)
                        {
                            frame = _currentFrame;
                        }
                        if (frame == null)
                        {
                            await SendResponseAsync(stream, 404, "Not Found", "text/plain", Encoding.UTF8.GetBytes("No frame"));
                            return;
                        }

                        var headersBuilder = new StringBuilder();
                        headersBuilder.Append("HTTP/1.1 200 OK\r\n");
                        headersBuilder.Append("Access-Control-Allow-Origin: *\r\n");
                        headersBuilder.Append("Content-Type: image/jpeg\r\n");
                        headersBuilder.Append($"Content-Length: {frame.Length}\r\n");
                        headersBuilder.Append("Connection: close\r\n\r\n");

                        await stream.WriteAsync(Encoding.UTF8.GetBytes(headersBuilder.ToString()));
                        await stream.WriteAsync(frame);
                        return;
                    }

                    await SendResponseAsync(stream, 404, "Not Found", "text/plain", Encoding.UTF8.GetBytes("Not Found"));
                }
                catch { }
            }
        }

        private async Task SendResponseAsync(NetworkStream stream, int statusCode, string statusMsg, string contentType, byte[] body)
        {
            var headers = $"HTTP/1.1 {statusCode} {statusMsg}\r\nContent-Type: {contentType}\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.UTF8.GetBytes(headers));
            await stream.WriteAsync(body);
        }

        private string GetLocalIpAddress(string targetIp)
        {
            try
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
                socket.Connect(targetIp, 8009);
                if (socket.LocalEndPoint is IPEndPoint ep)
                {
                    return ep.Address.ToString();
                }
            }
            catch { }

            try
            {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var ip in host.AddressList)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                    {
                        return ip.ToString();
                    }
                }
            }
            catch { }

            return "127.0.0.1";
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
