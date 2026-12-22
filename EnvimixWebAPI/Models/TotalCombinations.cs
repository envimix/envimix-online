namespace EnvimixWebAPI.Models;

public sealed record TotalCombinations(
    int EnvimixCount,
    int DefaultCarCount,
    int MapCount,
    Dictionary<string, int> EnvironmentMapCount,
    Dictionary<string, int> EnvironmentDefaultCarMapCount)
{
    public int TotalCount => EnvimixCount + DefaultCarCount;

    public int GetEnvimixCarCountForCombination(string car)
    {
        // the default car is never an Envimix combination, even on maps where it is disabled
        return MapCount - GetCountForCombination(EnvironmentMapCount, car);
    }

    public int GetDefaultCarCountForCombination(string car)
    {
        return GetCountForCombination(EnvironmentDefaultCarMapCount, car);
    }

    public int GetTotalCountForCombination(string car)
    {
        return GetEnvimixCarCountForCombination(car) + GetDefaultCarCountForCombination(car);
    }

    private static int GetCountForCombination(Dictionary<string, int> environmentMapCount, string car)
    {
        var environment = car switch
        {
            "CanyonCar_0" => "Canyon",
            "StadiumCar_0" => "Stadium",
            "ValleyCar_0" => "Valley",
            "LagoonCar_0" => "Lagoon",
            _ => null
        };

        return environment is null ? 0 : environmentMapCount.GetValueOrDefault(environment);
    }
}
