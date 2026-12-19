using System.Net;

using Microsoft.Extensions.DependencyInjection;

using ComunioAdminTools.Core;
using ComunioAdminTools.Core.Models;
using ComunioAdminTools.Core.Services;
using ComunioAdminTools.PredictionGenerator;

internal static class PredictionChecks
{
    public static async Task Run(string? capture)
    {
        await CheckDownload();

        (string Tag, string Name, int Id, int Probability)[] examples =
        [
            ("arnau-ortiz", "arnau ortiz", 11579, 50),
            ("yuri-berchiche", "yuri berchiche", 735, 90),
            ("kang-in-lee", "kang-in lee", 6337, 50),
            ("pape-gueye", "pape gueye", 8413, 70),
            ("marc-cucurella", "marc cucurella", 5013, 80),
            ("julen-agirrezabala", "julen agirrezabala", 9213, 95)
        ];

        var players = examples.Select(e => Player(e.Tag, e.Tag)).ToList();
        var html = string.Concat(examples.Select(e => Row(e.Id, e.Name, $"{e.Probability}%")));

        if (capture is not null)
        {
            var live = await Load(MarketParser.Generate(File.ReadAllText(capture), 400), players);
            Console.WriteLine($"Capture J{live?.Matchday}: {string.Join(", ", players.Select(p => live?.Players[p.Id]))}");
        }

        html += Row(1, "Á. B", "0%", "Rayo") + Row(2, "a b", "101%", "Atlético")
            + Row(3, "a b", null, "Atlético", 2) + Row(4, "a b", "50%", "Atlético", 2)
            + Row(5, "missing", null) + Row(6, "invalid", "-1%") + Row(7, "", "90%")
            + Row(8, "undated", "95%").Replace("J17", "");

        players.AddRange([
            Player("alias", " A-b!", "Rayo Vallecano", 9),
            Player("price", "ab", "Atletico", 1),
            Player("ambiguous", "ab", "Atlético", 2),
            Player("none", "ab", "Betis", 1),
            Player("wrongPrice", "ab", "Atlético", 3),
            Player("missing", "missing"), Player("invalid", "invalid"),
            Player("undated", "undated"),
            Player("empty", ""), Player("null", null)
        ]);

        var json = MarketParser.Generate(html);
        var report = await Load(json, players) ?? throw new Exception("Missing report");

        foreach (var example in examples)
        {
            if (report.Matchday != 17 || report.Players[example.Tag] != new PlayerPrediction(example.Id, example.Probability))
            {
                throw new Exception(example.Tag);
            }
        }

        var results = report.Players;

        if (results["alias"] != new PlayerPrediction(1, 0) || results["price"] != new PlayerPrediction(2, null)
            || results["undated"] != new PlayerPrediction(8, null)
            || results["ambiguous"] != new PlayerPrediction(null, null, true)
            || results["missing"] != new PlayerPrediction(5, null) || results["invalid"] != new PlayerPrediction(6, null)
            || new[] { "none", "wrongPrice", "empty", "null" }.Any(id => results[id] != new PlayerPrediction(null, null)))
        {
            throw new Exception("Incorrect prediction match");
        }

        foreach (var invalid in new[] { "<html/>", html + Row(9, "other", "50%").Replace("J17", "J18") })
        {
            try
            {
                MarketParser.Generate(invalid);
                throw new Exception("Invalid market accepted");
            }
            catch (InvalidDataException)
            {
                // A failed refresh must not replace the published file.
            }
        }

        var stale = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        stale["updatedAt"] = DateTimeOffset.UtcNow.AddDays(-7);
        var delayed = await Load(stale.ToJsonString(), players);

        if (delayed?.Players["arnau-ortiz"].Probability != 50)
        {
            throw new Exception("Delayed predictions lost");
        }

        var handler = new MarketHandler(stale.ToJsonString());
        var services = new ServiceCollection();
        services.AddComunioCore();
        services.AddHttpClient("FutbolFantasy").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();
        var predictions = provider.GetRequiredService<IStartingPredictions>();
        await predictions.Load(players);
        handler.Unavailable = true;
        var fallback = await predictions.Load(players);
        handler.Unavailable = false;
        var arnau = stale["players"]!.AsArray().Single(row => row!["id"]!.GetValue<int>() == 11579)!;
        arnau["probability"] = 0;
        handler.Body = stale.ToJsonString();
        var retry = await predictions.Load(players);

        if (handler.Calls != 3 || fallback?.Players["arnau-ortiz"].Probability != 50
            || retry?.Players["arnau-ortiz"].Probability != 0)
        {
            throw new Exception("Failed refresh lost predictions");
        }

        stale.AsObject().Remove("updatedAt");

        if (await Load("", players) != null || await Load("<html/>", players) != null
            || await Load(stale.ToJsonString(), players) is null || await Load("{}", players) != null)
        {
            throw new Exception("Invalid source accepted");
        }
    }

    private static async Task CheckDownload()
    {
        var handler = new GatewayHandler();
        using var client = new HttpClient(handler);
        using var log = new StringWriter();
        var delays = new List<double>();

        var download = new MarketDownload(client, log, delay =>
        {
            delays.Add(delay.TotalSeconds);
            return Task.CompletedTask;
        });

        var result = await download.Fetch();
        var details = log.ToString();

        if (result != "ok" || handler.Calls != 3 || !delays.SequenceEqual([5d, 10d])
            || !details.Contains("502 Bad Gateway") || !details.Contains("X-Request-Id: test-id")
            || !details.Contains("Upstream error") || details.Contains("private-value"))
        {
            throw new Exception("Unexpected retry or unsafe HTTP diagnostics");
        }

        if (await download.Fetch() != null || handler.Calls != 4)
        {
            throw new Exception("A forbidden request must not be retried");
        }
    }

    private static PlayerDetailsModel Player(string id, string? tag, string club = "Other", long price = 999)
        => new() { Id = id, BlogTag = tag, Name = tag?.Split('-').Last() ?? "", Club = new() { Name = club }, Price = price };

    private static string Row(int id, string name, string? probability, string club = "Club", int price = 1)
        => $"""
            <tr class="extra elemento_jugador" data-id="{id}" data-nombre="{name}" data-valor="{price}">
            <td class="player-equipo"><span>{club}</span></td><td class="probabilidad-widget">66%</td>
            <td class="rival-cell"><span class="rival-context-row"><b class="font-weight-bold">J17</b></span>
            {(probability is null ? "" : $"<span class='probabilidad-widget'><span>{probability}</span></span>")}</td></tr>
            """;

    private static async Task<PredictionReport?> Load(string html, List<PlayerDetailsModel> players)
    {
        var handler = new MarketHandler(html);
        var services = new ServiceCollection();
        services.AddComunioCore();
        services.AddHttpClient("FutbolFantasy").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();
        var service = provider.GetRequiredService<IStartingPredictions>();
        var report = await service.Load(players);

        if (handler.Calls != 1)
        {
            throw new Exception("Repeated market download");
        }

        return report;
    }

    private sealed class GatewayHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var status = ++Calls switch
            {
                1 or 2 => HttpStatusCode.BadGateway,
                3 => HttpStatusCode.OK,
                _ => HttpStatusCode.Forbidden
            };

            var body = status == HttpStatusCode.OK ? "ok" : "<title>Upstream error</title><p>token=private-value</p>";
            var response = new HttpResponseMessage(status) { Content = new StringContent(body) };
            response.Headers.Add("X-Request-Id", "test-id");
            response.Headers.Add("Set-Cookie", "id=private-value");
            return Task.FromResult(response);
        }
    }

    private sealed class MarketHandler(string html) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public bool Unavailable { get; set; }
        public string Body { get; set; } = html;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            await Task.Yield();
            return new(Unavailable || Body.Length == 0 ? HttpStatusCode.Forbidden : HttpStatusCode.OK)
            {
                Content = new StringContent(Body)
            };
        }
    }
}
