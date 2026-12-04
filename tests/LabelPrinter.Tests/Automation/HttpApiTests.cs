using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace LabelPrinter.Tests;

/// <summary>
/// The web address, on a free port of this machine and with a stand-in printer (nothing reaches a real one):
/// the key is needed, a job is taken and printed, one that cannot print is turned away saying why, the
/// templates and a job's progress can be asked for; and the request body read on its own, in both languages.
/// </summary>
public sealed class HttpApiTests : IDisposable
{
    private const string Key = "test-key-0123456789";
    private readonly string _folder = Directory.CreateTempSubdirectory("http").FullName;
    private readonly AutomationSettings _settings = new();
    private readonly JobQueue _queue;
    private readonly HttpApi _api;
    private readonly HttpClient _client;
    private readonly List<int> _printed = [];

    public HttpApiTests()
    {
        var library = new TemplateLibrary(_folder);
        library.Save("Jam", new LabelDocument().WithMain(new TextElement { Text = "{Product}" }, null, null));
        _queue = new JobQueue(() => _settings, library);
        _queue.SetPrinter(run =>
        {
            lock (_printed) _printed.Add(run.Total);
            return Task.FromResult<string?>(null);
        });
        int port = FreePort();
        _api = new HttpApi(port, Key, _queue, library);
        _client = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}/") };
        _client.DefaultRequestHeaders.Add("X-Api-Key", Key);
    }

    public void Dispose()
    {
        _client.Dispose();
        _api.Dispose();
        _queue.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    private Task<HttpResponseMessage> Post(string json) =>
        _client.PostAsync("print", new StringContent(json, Encoding.UTF8, "application/json"));

    private static async Task<JsonElement> Body(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task Without_the_key_nothing_is_answered()
    {
        using var stranger = new HttpClient { BaseAddress = _client.BaseAddress };
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("status")).StatusCode);
        stranger.DefaultRequestHeaders.Add("X-Api-Key", "wrong");
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.PostAsync("print", new StringContent("{\"template\":\"Jam\"}"))).StatusCode);
        using var inAddress = new HttpClient { BaseAddress = _client.BaseAddress };
        Assert.Equal(HttpStatusCode.Unauthorized, (await inAddress.GetAsync($"status?key={Key}")).StatusCode); // header only
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("status")).StatusCode);
        Assert.Empty(_queue.Jobs);
    }

    [Fact]
    public async Task A_key_too_short_lets_no_one_in()
    {
        int port = FreePort();
        using var api = new HttpApi(port, "", _queue, new TemplateLibrary(_folder));
        using var client = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}/") };
        client.DefaultRequestHeaders.Add("X-Api-Key", "");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("status")).StatusCode);
    }

    [Fact]
    public void The_web_address_is_off_until_turned_on_and_has_a_key_of_its_own()
    {
        var settings = new AutomationSettings();
        Assert.False(settings.HttpEnabled);
        Assert.True(settings.HttpKey.Length >= HttpApi.MinKeyLength);
        Assert.NotEqual(settings.HttpKey, new AutomationSettings().HttpKey);
    }

    [Fact]
    public async Task A_job_is_taken_printed_and_can_be_followed()
    {
        var response = await Post("{\"template\": \"Jam\", \"rows\": [{\"Product\": \"Blueberry\"}, {\"product\": 45}], \"copies\": 2}");
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        int id = (await Body(response)).GetProperty("id").GetInt32();
        var until = DateTime.UtcNow.AddSeconds(5);
        string status = "";
        while (status != "done" && DateTime.UtcNow < until)
        {
            status = (await Body(await _client.GetAsync($"jobs/{id}"))).GetProperty("status").GetString()!;
            await Task.Delay(30);
        }
        Assert.Equal("done", status);
        Assert.Equal([4], _printed);
        Assert.Equal(JobSource.Http, _queue.Find(id)!.Request.Source);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("jobs/999")).StatusCode);
    }

    [Fact]
    public async Task A_job_that_cannot_print_is_turned_away_saying_why()
    {
        var missing = await Post("{\"mal\": \"Jam\", \"felt\": {\"Name\": \"Blueberry\"}}");
        Assert.Equal((HttpStatusCode)422, missing.StatusCode);
        Assert.Contains("Product", (await Body(missing)).GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await Post("not json")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("nothing")).StatusCode);
        Assert.Empty(_printed);
    }

    [Fact]
    public async Task Lists_the_templates_with_their_fields_and_tells_the_status()
    {
        var templates = await _client.GetFromJsonAsync<JsonElement>("templates");
        var jam = Assert.Single(templates.EnumerateArray());
        Assert.Equal("Jam", jam.GetProperty("name").GetString());
        Assert.Equal(["Product"], jam.GetProperty("fields").EnumerateArray().Select(f => f.GetString()));
        var status = await _client.GetFromJsonAsync<JsonElement>("status");
        Assert.True(status.GetProperty("printer").GetBoolean());
        Assert.False(status.GetProperty("paused").GetBoolean());
    }

    [Fact]
    public void The_body_is_read_in_either_language_with_fields_over_rows()
    {
        var job = HttpPrintRequest.Parse("{\"Mal\": \"Jam\", \"rader\": [{\"A\": \"1\"}, {\"A\": \"2\"}], \"felt\": {\"B\": true}, \"antall\": \"3\"}",
            "me", out var problem);
        Assert.Null(problem);
        Assert.Equal("Jam", job!.Template);
        Assert.Equal(3, job.Copies);
        Assert.Equal("me", job.From);
        Assert.Equal(["1", "2"], job.Rows!.Select(r => r["a"]));
        Assert.All(job.Rows!, r => Assert.Equal("true", r["B"]));
        Assert.Null(HttpPrintRequest.Parse("{\"template\": \"Jam\", \"copies\": 1.5}", "me", out var copies));
        Assert.NotNull(copies);
        Assert.Null(HttpPrintRequest.Parse("{\"template\": \"Jam\", \"rows\": [{\"A\": [1]}]}", "me", out var rows));
        Assert.NotNull(rows);
        Assert.Null(HttpPrintRequest.Parse("[]", "me", out _));
        Assert.Null(HttpPrintRequest.Parse("{\"copies\": 1}", "me", out _));
    }
}
