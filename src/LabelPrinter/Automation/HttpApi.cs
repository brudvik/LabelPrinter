using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LabelPrinter;

/// <summary>
/// The web address other programs print through: off unless the user turns it on, on http://localhost:&lt;port&gt;/
/// only (no other machine can reach it), and only with the key in the X-Api-Key header (never in the address,
/// where it would end up in logs and histories; a key shorter than <see cref="MinKeyLength"/> lets no one in):
/// <list type="bullet">
/// <item>GET /status: whether jobs can print now, paused, how many wait.</item>
/// <item>GET /templates (/maler): the templates and the fields each one needs.</item>
/// <item>POST /print (/skriv-ut): a job (see <see cref="HttpPrintRequest"/>); answers its number and how it went.</item>
/// <item>GET /jobs/&lt;number&gt; (/jobber/…): how a job is going.</item>
/// </list>
/// Answers are JSON. No browser page can read them (no CORS headers), so a web page cannot use the key it
/// does not have, nor see what it would get.
/// </summary>
public sealed class HttpApi : IDisposable
{
    private const int MaxBody = 4 * 1024 * 1024;

    /// <summary>The shortest key that lets anyone in (a made one is 24 characters).</summary>
    public const int MinKeyLength = 16;
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly HttpListener _listener = new();
    private readonly JobQueue _queue;
    private readonly TemplateLibrary _library;
    private readonly byte[] _key;

    /// <summary>Starts listening; throws <see cref="HttpListenerException"/> if the port is taken.</summary>
    public HttpApi(int port, string key, JobQueue queue, TemplateLibrary library)
    {
        _queue = queue;
        _library = library;
        _key = Encoding.UTF8.GetBytes(key);
        _listener.Prefixes.Add($"http://localhost:{port}/");
        _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        _listener.Start();
        _ = Task.Run(Listen);
    }

    private async Task Listen()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try { context = await _listener.GetContextAsync(); }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException) { return; }
            _ = Task.Run(() => Answer(context));
        }
    }

    private async Task Answer(HttpListenerContext context)
    {
        var request = context.Request;
        try
        {
            if (!Allowed(request))
            {
                await Send(context, 401, new { error = Strings.HttpNoKey });
                return;
            }
            string[] path = request.Url!.AbsolutePath.Trim('/').ToLowerInvariant().Split('/', StringSplitOptions.RemoveEmptyEntries);
            string method = request.HttpMethod.ToUpperInvariant();
            switch (path)
            {
                case [] or ["status"] when method == "GET":
                    await Send(context, 200, new { printer = _queue.HasPrinter, paused = _queue.Paused, waiting = _queue.Waiting });
                    break;
                case ["templates" or "maler"] when method == "GET":
                    await Send(context, 200, JobBuilder.Templates(_library).Select(t => new { name = t.Name, fields = t.Fields }));
                    break;
                case ["print" or "skriv-ut"] when method == "POST":
                    await Print(context);
                    break;
                case ["jobs" or "jobber", var id] when method == "GET":
                    if (int.TryParse(id, out int number) && _queue.Find(number) is { } job) await Send(context, 200, Describe(job));
                    else await Send(context, 404, new { error = Strings.HttpNoJob });
                    break;
                default:
                    await Send(context, 404, new { error = Strings.HttpNotFound });
                    break;
            }
        }
        catch (Exception ex) when (ex is HttpListenerException or IOException or ObjectDisposedException)
        {
            // The caller went away mid-answer: nothing to tell.
        }
    }

    /// <summary>Takes the job in; answers 202 and its number, or 400 (unreadable) / 422 (turned away) and why.</summary>
    private async Task Print(HttpListenerContext context)
    {
        var request = context.Request;
        if (request.ContentLength64 > MaxBody)
        {
            await Send(context, 413, new { error = Strings.HttpTooBig });
            return;
        }
        string body;
        using (var reader = new StreamReader(request.InputStream, request.ContentEncoding ?? Encoding.UTF8))
            body = await reader.ReadToEndAsync();
        string from = request.Headers["X-Client"] is { Length: > 0 } client ? client : request.RemoteEndPoint.Address.ToString();
        if (HttpPrintRequest.Parse(body, from, out var problem) is not { } jobRequest)
        {
            await Send(context, 400, new { error = problem });
            return;
        }
        var job = _queue.Submit(jobRequest);
        await Send(context, job.Status == JobStatus.Failed ? 422 : 202, Describe(job));
    }

    private static object Describe(PrintJob job) => new
    {
        id = job.Id,
        status = job.Status.ToString().ToLowerInvariant(),
        template = job.Request.Template,
        labels = job.Labels,
        message = job.Message,
    };

    /// <summary>Whether the request carries the key (compared in constant time, so its length and letters cannot be guessed by timing).</summary>
    private bool Allowed(HttpListenerRequest request)
    {
        string? given = request.Headers["X-Api-Key"];
        return _key.Length >= MinKeyLength && given is not null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), _key);
    }

    private static async Task Send(HttpListenerContext context, int status, object value)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(value, Json);
        var response = context.Response;
        response.StatusCode = status;
        response.ContentType = "application/json; charset=utf-8";
        response.ContentLength64 = bytes.Length;
        await response.OutputStream.WriteAsync(bytes);
        response.Close();
    }

    public void Dispose()
    {
        try { _listener.Stop(); } catch (ObjectDisposedException) { }
        _listener.Close();
    }
}
