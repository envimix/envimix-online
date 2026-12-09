namespace EnvimixWebAPI.Models;

/// <param name="Laps">Lap count of the record, the map's when null.</param>
public sealed record AddHistoricRecordRequest(
    string Login,
    string CarId,
    int Gravity,
    int? Laps,
    int Time,
    DateTimeOffset DrivenAt);
