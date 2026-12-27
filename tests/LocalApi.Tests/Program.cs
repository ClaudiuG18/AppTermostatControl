using System.Net;
using System.Text;
using System.Text.Json;
using TermostatAndroid.Model;
using TermostatAndroid.Service;
using TermostatAndroid.ViewModel;

const string Ip = "192.168.2.144";
const string Id = "Test1";
const string Telemetry = """
    {"id":"Test1","temp":21.5,"rawTemp":26.5,"hum":60,"setpoint":20,"calibTemp":-5,"hyst":0.5,"relay":0,"sensorValid":true,"settingsPersisted":true,"gitDirty":false,"gitCommit":"09b00985dd93"}
    """;
const string Ack = """
    {"success":true,"id":"Test1","setpoint":25,"calibTemp":-5,"hyst":0.5,"relay":1,"settingsPersisted":true,"storageStatus":"saved"}
    """;

var tests = new (string Name, Func<Task> Run)[]
{
    ("Partial setpoint JSON contains only setpoint", () => Sync(() =>
        Check(JsonSerializer.Serialize(new EspControl(25), EspJsonContext.Default.EspControl) == """{"setpoint":25}"""))),
    ("Partial calibration JSON contains only calibTemp", () => Sync(() =>
        Check(JsonSerializer.Serialize(new EspControl(CalibTemp: -5), EspJsonContext.Default.EspControl) == """{"calibTemp":-5}"""))),
    ("Both values and no hysteresis", () => Sync(() =>
        Check(JsonSerializer.Serialize(new EspControl(25, -5), EspJsonContext.Default.EspControl) == """{"setpoint":25,"calibTemp":-5}"""))),
    ("Valid command boundaries", () => Sync(() =>
        Check(EspContract.IsValid(new EspControl(5, -20)) && EspContract.IsValid(new EspControl(30, 20))))),
    ("Invalid settings and empty command rejected", () => Sync(() =>
        Check(!EspContract.IsValid(new EspControl()) && !EspContract.IsValid(new EspControl(4.9)) &&
            !EspContract.IsValid(new EspControl(30.1)) && !EspContract.IsValid(new EspControl(25, 21)) &&
            !EspContract.IsValid(new EspControl(double.NaN)) && !EspContract.IsValid(new EspControl(CalibTemp: double.PositiveInfinity))))),
    ("Unchanged fields omitted with float tolerance", () => Sync(() =>
        Check(EspContract.Changes(20, -5, 25, -5.000001) == new EspControl(25)))),
    ("Conflict checks only edited fields", () => Sync(() =>
    {
        var current = new EspData { Setpoint = 20, CalibTemp = -4 };
        Check(!EspContract.HasConflict(new EspControl(25), 20, -5, current));
        Check(EspContract.HasConflict(new EspControl(CalibTemp: -6), 20, -5, current));
        current.Setpoint = 21;
        Check(EspContract.HasConflict(new EspControl(25), 20, -5, current));
    })),
    ("Telemetry and false diagnostic flags preserved", async () =>
    {
        using var handler = Respond(Telemetry);
        using var client = new HttpClient(handler);
        var data = await new EspService(client).GetEspData(Ip);
        Check(data is { Id: Id, Temp: 21.5, Hum: 60, GitDirty: false, SensorValid: true, SettingsPersisted: true });
        Check(handler.LastUri == $"http://{Ip}/api/data" && handler.Calls == 1);
        Check(handler.LastConnectionClose == true);
    }),
    ("Sensor fault accepts null measurements", async () =>
    {
        using var handler = Respond(Telemetry.Replace("21.5", "null").Replace("26.5", "null")
            .Replace("\"hum\":60", "\"hum\":null").Replace("\"sensorValid\":true", "\"sensorValid\":false"));
        using var client = new HttpClient(handler);
        var data = await new EspService(client).GetEspData(Ip);
        Check(data is { SensorValid: false, Temp: null, Hum: null, UsableTemperature: null });
    }),
    ("Fault masks numeric stale measurements", async () =>
    {
        using var handler = Respond(Telemetry.Replace("\"sensorValid\":true", "\"sensorValid\":false"));
        using var client = new HttpClient(handler);
        var data = await new EspService(client).GetEspData(Ip);
        Check(data is { SensorValid: false, Temp: 21.5, UsableTemperature: null, UsableHumidity: null });
    }),
    ("Legacy telemetry missing diagnostics remains readable", async () =>
    {
        using var handler = Respond("""{"id":"Test1","temp":21,"rawTemp":26,"hum":60,"setpoint":20,"calibTemp":-5,"hyst":0.5,"relay":0}""");
        using var client = new HttpClient(handler);
        var data = await new EspService(client).GetEspData(Ip);
        Check(data is { SensorValid: null, SettingsPersisted: null, UsableTemperature: 21 });
    }),
    ("Malformed telemetry and invalid values are rejected", async () =>
    {
        foreach (var invalid in new[] { "{", "{}", Telemetry.Replace("\"relay\":0", "\"relay\":2"),
            Telemetry.Replace("\"setpoint\":20", "\"setpoint\":31"), Telemetry.Replace("\"temp\":21.5", "\"temp\":null") })
        {
            using var handler = Respond(invalid);
            using var client = new HttpClient(handler);
            Check(await new EspService(client).GetEspData(Ip) is null);
        }
    }),
    ("Offline configured card has no fabricated telemetry", () => Sync(() =>
    {
        var card = new EspCardViewModel(new EspConfig { Id = Id, Name = "Bench", IpAddress = Ip });
        Check(!card.IsOnline && card.ConnectionStatus == "Offline" && card.Name == "Bench");
        Check(card.Temp is null && card.Hum is null && card.Setpoint is null &&
            card.CalibTemp is null && card.Relay is null && card.CurrentEspData is null);
    })),
    ("Heating indicator maps relay to distinct reported states", () => Sync(() =>
    {
        Check(HeatingStatus.FromRelay(1) == HeatingState.On);
        Check(HeatingStatus.FromRelay(0) == HeatingState.Off);
        Check(HeatingStatus.FromRelay(null) == HeatingState.Unknown);
        Check(HeatingStatus.FromRelay(2) == HeatingState.Unknown);
        Check(HeatingStatus.Icon(HeatingState.On) == "🔥");
        Check(HeatingStatus.Icon(HeatingState.Off) == "⚪");
        Check(HeatingStatus.Icon(HeatingState.Unknown) == "?");
        Check(HeatingStatus.Caption(HeatingState.On).EndsWith("ON"));
        Check(HeatingStatus.Caption(HeatingState.Off).EndsWith("OFF"));
        Check(HeatingStatus.Caption(HeatingState.Unknown).EndsWith("Necunoscută"));
    })),
    ("Heating indicator updates on relay changes, expiry and recovery", () => Sync(() =>
    {
        long now = 100;
        var card = new EspCardViewModel(new EspConfig { Id = Id, Name = "Bench", IpAddress = Ip }, () => now);
        var notifications = new List<string?>();
        card.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);
        Check(card.HeatingState == HeatingState.Unknown);
        card.UpdateData(new EspData { Relay = 1 });
        Check(card.HeatingState == HeatingState.On && card.HeatingIcon == "🔥" && notifications.Contains(nameof(EspCardViewModel.HeatingState)) && notifications.Contains(nameof(EspCardViewModel.HeatingIcon)) && notifications.Contains(nameof(EspCardViewModel.HeatingCaption)));
        notifications.Clear();
        card.UpdateData(new EspData { Relay = 0 });
        Check(card.HeatingState == HeatingState.Off && notifications.Contains(nameof(EspCardViewModel.HeatingState)));
        notifications.Clear();
        now += EspCardViewModel.TelemetryMaxAgeMs;
        card.ExpireIfStale();
        Check(card.HeatingState == HeatingState.Unknown && card.HeatingIcon == "?" && notifications.Contains(nameof(EspCardViewModel.HeatingState)) && notifications.Contains(nameof(EspCardViewModel.HeatingIcon)) && notifications.Contains(nameof(EspCardViewModel.HeatingCaption)));
        notifications.Clear();
        card.UpdateData(new EspData { Relay = 1 });
        Check(card.HeatingState == HeatingState.On && notifications.Contains(nameof(EspCardViewModel.HeatingState)));
        notifications.Clear();
        card.RequestFailed();
        Check(card.HeatingState == HeatingState.Unknown && notifications.Contains(nameof(EspCardViewModel.HeatingState)));
    })),
    ("Card disconnect clears stale values and reconnect restores telemetry", () => Sync(() =>
    {
        var card = new EspCardViewModel(new EspConfig { Id = Id, Name = "Bench", IpAddress = Ip });
        var data = JsonSerializer.Deserialize(Telemetry, EspJsonContext.Default.EspData)!;
        card.UpdateData(data);
        Check(card.IsOnline && card.Temp == 21.5 && card.Setpoint == 20 && card.Relay == 0);
        card.RequestFailed();
        card.RequestFailed();
        Check(!card.IsOnline && card.ConnectionStatus == "Offline" && card.Id == Id && card.IpAddress == Ip);
        Check(card.Temp is null && card.Hum is null && card.Setpoint is null && card.Relay is null &&
            card.CurrentEspData is null);
        card.UpdateData(data);
        Check(card.IsOnline && card.ConnectionStatus == "Online" && card.Temp == 21.5 &&
            card.Setpoint == 20 && card.CurrentEspData == data);
    })),
    ("Telemetry freshness expires without a polling response and recovers", () => Sync(() =>
    {
        long now = 100;
        var card = new EspCardViewModel(new EspConfig { Id = Id, Name = "Bench", IpAddress = Ip }, () => now);
        var data = JsonSerializer.Deserialize(Telemetry, EspJsonContext.Default.EspData)!;
        var notifications = new List<string?>();
        card.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);
        card.UpdateData(data);
        now += EspCardViewModel.TelemetryMaxAgeMs - 1;
        card.ExpireIfStale();
        Check(card.IsOnline);
        now++;
        notifications.Clear();
        card.ExpireIfStale();
        Check(!card.IsOnline && card.CurrentEspData is null &&
            notifications.Contains(nameof(EspCardViewModel.IsOnline)) &&
            notifications.Contains(nameof(EspCardViewModel.ConnectionStatus)));
        card.UpdateData(data);
        card.ExpireIfStale();
        Check(card.IsOnline && card.Temp == 21.5);
    })),
    ("Private IPv4 range boundaries", () => Sync(() =>
    {
        foreach (var address in new[] { "10.0.0.1", "172.16.0.1", "172.31.255.254", "192.168.2.144" })
            Check(EspContract.IsPrivateIPv4(address));
        foreach (var address in new[] { "172.15.0.1", "172.32.0.1", "127.0.0.1", "192.168.002.144", "192.168.2" })
            Check(!EspContract.IsPrivateIPv4(address));
    })),
    ("Non-private or malformed address makes no request", async () =>
    {
        using var handler = Respond(Telemetry);
        using var client = new HttpClient(handler);
        var service = new EspService(client);
        foreach (var address in new[] { "8.8.8.8", "::1", "192.168.2.144:80", "192.168.2.144/path" })
            Check(await service.GetEspData(address) is null);
        Check(handler.Calls == 0);
    }),
    ("Successful POST verifies ACK, persistence and exact body", async () =>
    {
        using var handler = Respond(Ack);
        using var client = new HttpClient(handler);
        var result = await new EspService(client).SetControl(Ip, Id, new EspControl(25));
        Check(result is { Outcome: ControlOutcome.Applied, Response.SettingsPersisted: true });
        Check(handler.LastMethod == HttpMethod.Post && handler.LastUri == $"http://{Ip}/api/control");
        Check(handler.LastBody == """{"setpoint":25}""" && handler.Calls == 1);
        Check(handler.LastContentLength == Encoding.UTF8.GetByteCount(handler.LastBody!));
        Check(handler.LastContentType == "application/json" && handler.LastConnectionClose == true);
    }),
    ("Persistence failure is applied, not saved", async () =>
        await CheckAck(Ack.Replace("\"settingsPersisted\":true", "\"settingsPersisted\":false"), ControlOutcome.Applied, false)),
    ("Missing persistence is unknown, not saved", async () =>
        await CheckAck(Ack.Replace("\"settingsPersisted\":true,", ""), ControlOutcome.Applied, null)),
    ("HTTP success with success false is rejected", async () =>
        await CheckAck("""{"success":false,"error":"Invalid control parameters"}""", ControlOutcome.Rejected, null)),
    ("Wrong device ACK is unconfirmed", async () =>
        await CheckAck(Ack.Replace("Test1", "Other"), ControlOutcome.Unconfirmed, true)),
    ("Mismatched values, missing success, malformed ACK unconfirmed", async () =>
    {
        await CheckAck(Ack.Replace("\"setpoint\":25", "\"setpoint\":24"), ControlOutcome.Unconfirmed, true);
        await CheckAck("""{"ok":true}""", ControlOutcome.Unconfirmed, null);
        await CheckAck("{", ControlOutcome.Unconfirmed, null);
    }),
    ("HTTP 400 rejected, HTTP 503 unconfirmed", async () =>
    {
        await CheckAck("{}", ControlOutcome.Rejected, null, HttpStatusCode.BadRequest);
        await CheckAck("{}", ControlOutcome.Unconfirmed, null, HttpStatusCode.ServiceUnavailable);
    }),
    ("HTTP rejection preserves ESP error message", async () =>
    {
        using var handler = Respond("""{"error":"No JSON body"}""", HttpStatusCode.BadRequest);
        using var client = new HttpClient(handler);
        var result = await new EspService(client).SetControl(Ip, Id, new EspControl(25));
        Check(result is { Outcome: ControlOutcome.Rejected, Response.Error: "No JSON body" });
        Check(handler.Calls == 1);
    }),
    ("Non-JSON HTTP rejection preserves status", async () =>
    {
        using var handler = Respond("Bad request", HttpStatusCode.BadRequest);
        using var client = new HttpClient(handler);
        var result = await new EspService(client).SetControl(Ip, Id, new EspControl(25));
        Check(result is { Outcome: ControlOutcome.Rejected, Response.Error: "HTTP 400" });
        Check(handler.Calls == 1);
    }),
    ("Invalid command makes no request", async () =>
    {
        using var handler = Respond(Ack);
        using var client = new HttpClient(handler);
        var result = await new EspService(client).SetControl(Ip, Id, new EspControl(31));
        Check(result.Outcome == ControlOutcome.Rejected && handler.Calls == 0);
    }),
    ("Timeout is unconfirmed and never retried", async () =>
    {
        using var handler = new FakeHandler((_, _) => throw new TaskCanceledException("Timeout"));
        using var client = new HttpClient(handler);
        var result = await new EspService(client).SetControl(Ip, Id, new EspControl(25));
        Check(result.Outcome == ControlOutcome.Unconfirmed && handler.Calls == 1);
    }),
    ("Telemetry resumes after transport and native-handler failures", async () =>
    {
        int calls = 0;
        using var handler = new FakeHandler((_, _) =>
        {
            calls++;
            if (calls == 1) throw new HttpRequestException("ESP disconnected");
            if (calls == 2) throw new InvalidOperationException("Simulated native handler failure");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(Telemetry, Encoding.UTF8, "application/json")
            });
        });
        using var client = new HttpClient(handler);
        var service = new EspService(client);
        Check(await service.GetEspData(Ip) is null);
        Check(await service.GetEspData(Ip) is null);
        Check(await service.GetEspData(Ip) is { Id: Id });
        Check(calls == 3 && handler.LastConnectionClose == true);
    }),
    ("Explicit cancellation propagates", async () =>
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var handler = new FakeHandler((_, token) => Task.FromCanceled<HttpResponseMessage>(token));
        using var client = new HttpClient(handler);
        try { await new EspService(client).GetEspData(Ip, cancellation.Token); }
        catch (OperationCanceledException) { return; }
        throw new Exception("Expected cancellation");
    })
};

int failures = 0;
foreach (var (name, run) in tests)
{
    try { await run(); Console.WriteLine($"PASS {name}"); }
    catch (Exception ex) { failures++; Console.Error.WriteLine($"FAIL {name}: {ex.Message}"); }
}
Console.WriteLine($"{tests.Length - failures}/{tests.Length} passed");
return failures == 0 ? 0 : 1;

static Task Sync(Action action) { action(); return Task.CompletedTask; }
static void Check(bool condition) { if (!condition) throw new Exception("Assertion failed"); }

static FakeHandler Respond(string body, HttpStatusCode status = HttpStatusCode.OK) =>
    new((_, _) => Task.FromResult(new HttpResponseMessage(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    }));

static async Task CheckAck(string json, ControlOutcome expected, bool? persisted,
    HttpStatusCode status = HttpStatusCode.OK)
{
    using var handler = Respond(json, status);
    using var client = new HttpClient(handler);
    var result = await new EspService(client).SetControl("192.168.2.144", "Test1", new EspControl(25));
    Check(result.Outcome == expected && result.Response?.SettingsPersisted == persisted && handler.Calls == 1);
}

sealed class FakeHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    public int Calls { get; private set; }
    public string? LastBody { get; private set; }
    public long? LastContentLength { get; private set; }
    public string? LastContentType { get; private set; }
    public bool? LastConnectionClose { get; private set; }
    public string? LastUri { get; private set; }
    public HttpMethod? LastMethod { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls++;
        LastUri = request.RequestUri?.AbsoluteUri;
        LastMethod = request.Method;
        LastConnectionClose = request.Headers.ConnectionClose;
        LastContentLength = request.Content?.Headers.ContentLength;
        LastContentType = request.Content?.Headers.ContentType?.ToString();
        LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        return await respond(request, cancellationToken);
    }
}
