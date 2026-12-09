using System.ComponentModel.DataAnnotations;

namespace EnvimixWebAPI.Entities;

public sealed class MapEntity
{
    [StringLength(34)]
    public required string Id { get; set; }

    [StringLength(255)]
    public string Name { get; set; } = "";

    public TitleEntity? TitlePack { get; set; }
    public string? TitlePackId { get; set; }

    public ServerEntity? FirstAppearedOnServer { get; set; }
    public string? FirstAppearedOnServerId { get; set; }

    public bool IsCampaignMap { get; set; }
    public int? Order { get; set; }
    public int Laps { get; set; }

    [StringLength(64)]
    public string Collection { get; set; } = "";

    [StringLength(64)]
    public string? AuthorLogin { get; set; }

    [StringLength(255)]
    public string? AuthorNickname { get; set; }

    public CampaignEntity? Campaign { get; set; }
    public int? CampaignId { get; set; }

    public MapDataEntity? Data { get; set; }
    public int? DataId { get; set; }

    public int AuthorTime { get; set; }
    public int GoldTime { get; set; }
    public int SilverTime { get; set; }
    public int BronzeTime { get; set; }

    public CarEntity? DefaultCar { get; set; }
    public string? DefaultCarId { get; set; }

    /// <summary>
    /// Medal points required to unlock the map in campaign progression (e.g. the Opreax world map).
    /// </summary>
    public int? UnlockMedalPoints { get; set; }

    /// <summary>
    /// The map contains a secret that players can find (reported via the map secret endpoint).
    /// </summary>
    public bool HasSecret { get; set; }

    /// <summary>
    /// The map is only accessible once the player has found all secrets in its campaign.
    /// </summary>
    public bool SecretReward { get; set; }

    public bool IsDefaultCar(string carId)
        => GetDefaultCarId(DefaultCarId, Collection) == carId;

    /// <summary>
    /// The map's own default car if set, otherwise the car of its environment. Null when unknown.
    /// </summary>
    public static string? GetDefaultCarId(string? defaultCarId, string collection)
    {
        if (!string.IsNullOrWhiteSpace(defaultCarId))
        {
            return defaultCarId;
        }

        return collection switch
        {
            "Canyon" => "CanyonCar",
            "Stadium" => "StadiumCar",
            "Valley" => "ValleyCar",
            "Lagoon" => "LagoonCar",
            _ => null
        };
    }

    // cycle issues when caching
    //public ICollection<EnvimaniaSessionEntity> EnvimaniaSessions { get; } = [];
    //public ICollection<RecordEntity> Records { get; } = [];
}
