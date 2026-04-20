using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Sts2AgentBridge.Sts2AgentBridgeCode;

public sealed class LocalHttpBridgeServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly StateSnapshotBuilder _snapshotBuilder;
    private readonly EventLog _eventLog;
    private readonly ConcurrentQueue<QueuedCommand> _commandQueue;
    private readonly CancellationTokenSource _cts = new();
    private Task? _serverTask;

    public string Url { get; }

    public LocalHttpBridgeServer(
        string url,
        StateSnapshotBuilder snapshotBuilder,
        EventLog eventLog,
        ConcurrentQueue<QueuedCommand> commandQueue)
    {
        Url = url;
        _snapshotBuilder = snapshotBuilder;
        _eventLog = eventLog;
        _commandQueue = commandQueue;
        _listener.Prefixes.Add(url);
    }

    public void Start()
    {
        try
        {
            _listener.Start();
            _serverTask = Task.Run(ListenLoop);
            MainFile.Logger.Info($"Local bridge server listening on {Url}");
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"Failed to start local bridge server: {ex}");
            _eventLog.Append("server_start_failed", new { error = ex.ToString() });
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        if (_listener.IsListening)
        {
            _listener.Stop();
        }

        _listener.Close();
        _cts.Dispose();
    }

    private async Task ListenLoop()
    {
        while (!_cts.IsCancellationRequested && _listener.IsListening)
        {
            try
            {
                HttpListenerContext context = await _listener.GetContextAsync();
                _ = Task.Run(() => Handle(context));
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (HttpListenerException)
            {
                return;
            }
            catch (Exception ex)
            {
                _eventLog.Append("server_loop_error", new { error = ex.ToString() });
            }
        }
    }

    private async Task Handle(HttpListenerContext context)
    {
        try
        {
            string path = context.Request.Url?.AbsolutePath.TrimEnd('/') ?? "";
            if (context.Request.HttpMethod == "GET" && (path == "" || path == "/state"))
            {
                await WriteJson(context, _snapshotBuilder.Build());
                return;
            }

            if (context.Request.HttpMethod == "GET" && path == "/events")
            {
                int limit = 100;
                string? limitValue = context.Request.QueryString["limit"];
                if (!string.IsNullOrWhiteSpace(limitValue) && int.TryParse(limitValue, out int parsed))
                {
                    limit = parsed;
                }

                await WriteJson(context, new { events = _eventLog.Recent(limit) });
                return;
            }

            if (context.Request.HttpMethod == "POST" && path == "/command")
            {
                await HandleCommand(context);
                return;
            }

            context.Response.StatusCode = 404;
            await WriteJson(context, new { error = "not_found" });
        }
        catch (Exception ex)
        {
            context.Response.StatusCode = 500;
            await WriteJson(context, new { error = ex.Message });
        }
    }

    private async Task HandleCommand(HttpListenerContext context)
    {
        using StreamReader reader = new(context.Request.InputStream, context.Request.ContentEncoding);
        string body = await reader.ReadToEndAsync();
        JsonDocument command = JsonDocument.Parse(body);
        QueuedCommand queued = new(command);
        _commandQueue.Enqueue(queued);

        Task finished = await Task.WhenAny(queued.Completion, Task.Delay(TimeSpan.FromSeconds(10), _cts.Token));
        if (finished != queued.Completion)
        {
            context.Response.StatusCode = 202;
            await WriteJson(context, new { success = false, message = "Command queued but did not finish within 10 seconds." });
            return;
        }

        CommandResult result = await queued.Completion;
        context.Response.StatusCode = result.Success ? 200 : 400;
        await WriteJson(context, result);
    }

    private static async Task WriteJson(HttpListenerContext context, object payload)
    {
        string json = JsonSerializer.Serialize(payload, JsonOptions.Pretty);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.ContentLength64 = bytes.Length;
        await context.Response.OutputStream.WriteAsync(bytes);
        context.Response.Close();
    }
}
