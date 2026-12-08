namespace EnvimixWebAPI.Models;

public sealed record PlayerInfo(
    string Login,
    string? Nickname,
    string? Zone,
    int RecordCount,
    RecordInfo[] RecentRecords,
    bool? CanAccessUnreleased = null,
    CampaignMedalPoints? OpreaxMedalPoints = null);

public sealed record CampaignMedalPoints(int Points, int MaxPoints);
