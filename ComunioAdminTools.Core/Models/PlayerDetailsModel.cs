using Newtonsoft.Json;

namespace ComunioAdminTools.Core.Models;

public sealed class PlayerDetailsModel
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? BlogTag { get; set; }
    public long? Price { get; set; }
    public ClubModel? Club { get; set; }
    public MatchModel[]? NextMatches { get; set; }

    [JsonProperty("_links")]
    public LinksModel? Links { get; set; }

    [JsonProperty("type")]
    public PlayerPosition? Position { get; set; }

    public PlayerStatus? Status { get; set; }
    public string? StatusInfo { get; set; }

    [JsonProperty("position")]
    public int? LineupPosition { get; set; }

    public bool? IsHome
    {
        get
        {
            if (Club?.Id is not int id || NextMatches?.FirstOrDefault() is not { } match)
            {
                return null;
            }

            if (match.HomeClub?.Id == id)
            {
                return true;
            }

            return match.GuestClub?.Id == id ? false : null;
        }
    }

    public ClubModel? Opponent => IsHome switch
    {
        true => NextMatches?.FirstOrDefault()?.GuestClub,
        false => NextMatches?.FirstOrDefault()?.HomeClub,
        _ => null
    };

    public sealed class ClubModel
    {
        public int? Id { get; set; }
        public string Name { get; set; } = "";

        [JsonProperty("_links")]
        public LinksModel? Links { get; set; }
    }

    public sealed class MatchModel
    {
        public ClubModel? HomeClub { get; set; }
        public ClubModel? GuestClub { get; set; }
    }

    public sealed class LinksModel
    {
        public LinkModel? Photo { get; set; }
        public LinkModel? Logo { get; set; }
    }

    public sealed class LinkModel
    {
        public string? Href { get; set; }
    }
}
