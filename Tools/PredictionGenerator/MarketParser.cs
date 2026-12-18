using System.Globalization;
using System.Net;
using System.Text.Json;

using HtmlAgilityPack;

namespace ComunioAdminTools.PredictionGenerator;

public static class MarketParser
{
    public static string Generate(string html, int minimumPlayers = 1)
    {
        var document = new HtmlDocument { OptionMaxNestedChildNodes = 128 };
        document.LoadHtml(html);
        var rows = new List<Row>();
        int? matchday = null;

        foreach (var node in document.DocumentNode.Descendants("tr").Where(n => n.HasClass("elemento_jugador")))
        {
            var name = Attribute(node, "data-nombre");
            var rival = Find(node, "rival-cell");
            var label = Content(Find(Find(rival, "rival-context-row"), "font-weight-bold"));

            if (name.Length == 0 || !Number(Attribute(node, "data-id"), out var id) || id <= 0)
            {
                continue;
            }

            var widget = "";

            if (label.StartsWith('J') && Number(label[1..], out var day) && day > 0)
            {
                if (matchday.HasValue && matchday != day)
                {
                    throw new InvalidDataException($"Jornadas mezcladas: {matchday} y {day}.");
                }

                matchday = day;
                widget = Content(Find(rival, "probabilidad-widget"));
            }

            var club = Content(Find(node, "player-equipo")?.Descendants("span").FirstOrDefault());

            int? probability = widget.EndsWith('%') && Number(widget[..^1].Trim(), out var value) && value <= 100
                ? value : null;

            long? price = long.TryParse(Attribute(node, "data-valor"), NumberStyles.None, CultureInfo.InvariantCulture, out var amount)
                ? amount : null;

            rows.Add(new(id, name, club, price, probability));
        }

        var valid = rows.Count(row => row.Probability.HasValue);

        if (matchday is null || valid < minimumPlayers)
        {
            throw new InvalidDataException($"Jornada {matchday?.ToString() ?? "desconocida"}, {rows.Count} filas, {valid} porcentajes válidos, mínimo {minimumPlayers}.");
        }

        return JsonSerializer.Serialize(new { matchday, updatedAt = DateTimeOffset.UtcNow, players = rows }, JsonSerializerOptions.Web);
    }

    private static HtmlNode? Find(HtmlNode? parent, string cssClass)
        => parent?.Descendants().FirstOrDefault(n => n.NodeType == HtmlNodeType.Element && n.HasClass(cssClass));

    private static string Content(HtmlNode? node) => WebUtility.HtmlDecode(node?.InnerText ?? "").Trim();

    private static string Attribute(HtmlNode node, string key) => WebUtility.HtmlDecode(node.GetAttributeValue(key, "")).Trim();

    private static bool Number(string text, out int number)
        => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);

    private sealed record Row(int Id, string Name, string Club, long? Price, int? Probability);
}
