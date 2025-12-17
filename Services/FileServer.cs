using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace localDrop.Services;

public class FileServer
{
    readonly HttpListener _listener = new();
    string? _filePath;
    public string? Url { get; private set; }
    public event Action<long, long, double>? ProgressChanged;

    public void Start()
    {
        var address = GetLocalAddress();
        if (address == null)
            return;

        Url = $"http://{address}:5055";
        _listener.Prefixes.Add($"{Url}/");
        _listener.Start();
        Task.Run(HandleRequests);
    }

    public void SetFile(string? path)
    {
        _filePath = path;
    }

    async Task HandleRequests()
    {
        while (_listener.IsListening)
        {
            var context = await _listener.GetContextAsync();
            if (context.Request.Url?.AbsolutePath == "/download" && _filePath != null)
            {
                await StreamFile(context);
            }
            else
            {
                context.Response.StatusCode = 404;
                context.Response.Close();
            }
        }
    }

    async Task StreamFile(HttpListenerContext context)
    {
        var path = _filePath;
        if (path == null)
        {
            context.Response.StatusCode = 404;
            context.Response.Close();
            return;
        }

        var file = new FileInfo(path);
        if (!file.Exists)
        {
            context.Response.StatusCode = 404;
            context.Response.Close();
            return;
        }

        context.Response.ContentType = "application/octet-stream";
        context.Response.ContentLength64 = file.Length;

        var buffer = new byte[64 * 1024];
        long sent = 0;
        var stopwatch = Stopwatch.StartNew();

        using var stream = file.OpenRead();
        int read;
        while ((read = await stream.ReadAsync(buffer, 0, buffer.Length)) > 0)
        {
            await context.Response.OutputStream.WriteAsync(buffer, 0, read);
            sent += read;
            var elapsed = Math.Max(stopwatch.Elapsed.TotalSeconds, 0.001);
            var speed = sent / elapsed;
            ProgressChanged?.Invoke(sent, file.Length, speed);
        }

        await context.Response.OutputStream.FlushAsync();
        context.Response.OutputStream.Close();
        ProgressChanged?.Invoke(file.Length, file.Length, 0);
    }

    static string? GetLocalAddress()
    {
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != OperationalStatus.Up)
                continue;

            foreach (var address in network.GetIPProperties().UnicastAddresses)
            {
                if (address.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address.Address))
                    return address.Address.ToString();
            }
        }

        return null;
    }
}
