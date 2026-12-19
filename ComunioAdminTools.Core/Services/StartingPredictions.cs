using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Logging;

using ComunioAdminTools.Core.Models;

namespace ComunioAdminTools.Core.Services;

public interface IStartingPredictions
{
    Task<PredictionReport?> Load(IReadOnlyList<PlayerDetailsModel> players);
}

public sealed record PredictionReport(int Matchday, IReadOnlyDictionary<string, PlayerPrediction> Players);

public sealed record PlayerPrediction(int? FutbolFantasyId, int? Probability, bool Ambiguous = false);

public sealed class StartingPredictions(IHttpClientFactory factory, ILogger<StartingPredictions> logger)
    : IStartingPredictions
{
    private readonly SemaphoreSlim refresh = new(1, 1);
    private Snapshot? snapshot;

    public async Task<PredictionReport?> Load(IReadOnlyList<PlayerDetailsModel> players)
    {
        var current = await GetSnapshot();

        if (current is null)
        {
            return null;
        }

        return BuildReport(players, current);
    }

    private PredictionReport BuildReport(IReadOnlyList<PlayerDetailsModel> players, Snapshot current)
    {
        var results = new Dictionary<string, PlayerPrediction>();

        foreach (var player in players)
        {
            results[player.Id] = Match(player, current.Rows);
        }

        var matched = results.Values.Count(p => p.FutbolFantasyId.HasValue);
        var ambiguous = results.Values.Count(p => p.Ambiguous);

        logger.LogInformation("FútbolFantasy J{Day}: {Rows} rows, {Matched} matched, {Missing} unmatched, {Ambiguous} ambiguous",
            current.Matchday, current.Rows.Count, matched, results.Count - matched - ambiguous, ambiguous);

        return new(current.Matchday, results);
    }

    private async Task<Snapshot?> GetSnapshot()
    {
        await refresh.WaitAsync();

        try
        {
            using var client = factory.CreateClient("FutbolFantasy");
            var json = await client.GetByteArrayAsync($"?request={Guid.NewGuid():N}");
            var feed = JsonSerializer.Deserialize(json, PredictionJson.Default.PredictionFeed);

            if (feed?.Players is not { Count: > 0 })
            {
                throw new InvalidDataException("Invalid predictions");
            }

            var rows = feed.Players
                .Where(row => row is not null && !string.IsNullOrWhiteSpace(row.Name))
                .Select(row => row with { Name = Normalize(row.Name), Club = Club(row.Club) })
                .ToList();

            snapshot = new(feed.Matchday, rows);
            return snapshot;
        }
        catch (Exception error)
        {
            logger.LogWarning("FútbolFantasy unavailable ({Error})", error.GetType().Name);
            return snapshot;
        }
        finally
        {
            refresh.Release();
        }
    }

    private static PlayerPrediction Match(PlayerDetailsModel player, List<PredictionRow> rows)
    {
        var key = Normalize(player.BlogTag);

        if (key.Length == 0)
        {
            return new(null, null);
        }

        var candidates = rows.FindAll(row => row.Name == key);

        if (candidates.Count > 1)
        {
            var club = Club(player.Club?.Name);
            candidates.RemoveAll(row => club.Length == 0 || row.Club != club);
        }

        if (candidates.Count > 1 && player.Price.HasValue)
        {
            candidates.RemoveAll(row => row.Price != player.Price);
        }

        return candidates.Count == 1
            ? new(candidates[0].Id, candidates[0].Probability)
            : new(null, null, candidates.Count > 1);
    }

    private static string Normalize(string? text)
        => new string((text ?? "").Normalize(NormalizationForm.FormD).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    private static string Club(string? text) => Normalize(text) switch
    {
        "rayovallecano" => "rayo",
        var key => key
    };

    private sealed record Snapshot(int Matchday, List<PredictionRow> Rows);
}

internal sealed record PredictionFeed(int Matchday, List<PredictionRow> Players);
internal sealed record PredictionRow(int Id, string Name, string Club, long? Price, int? Probability);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(PredictionFeed))]
internal partial class PredictionJson : JsonSerializerContext;
