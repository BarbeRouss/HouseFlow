namespace HouseFlow.Web.Services;

/// <summary>
/// C6: how many skeleton rows to show for a list while it loads = the number of rows of the last successful load of
/// the same list in this session (3 the first time). In memory only (scoped: one instance per browser tab),
/// nothing is persisted. Keys name one list each (<see cref="Keys"/>).
/// </summary>
public sealed class SkeletonCountCache
{
    /// <summary>Rows shown before a list has ever loaded.</summary>
    public const int DefaultCount = 3;

    /// <summary>Upper bound: a skeleton of a hundred rows would be noise, not a preview of the layout.</summary>
    public const int MaxCount = 12;

    private readonly Dictionary<string, int> _counts = new();

    /// <summary>Last known number of rows of the list <paramref name="key"/>, between 1 and <see cref="MaxCount"/>; 3 if unknown.</summary>
    /// <remarks>An empty list is remembered as 0 but answers 1: a skeleton of 0 rows would make the layout jump when the « empty » block arrives.</remarks>
    public int Get(string key) =>
        _counts.TryGetValue(key, out var count) ? Math.Clamp(count, 1, MaxCount) : DefaultCount;

    public void Set(string key, int count) => _counts[key] = Math.Max(0, count);

    public static class Keys
    {
        public const string DashboardTasks = "dashboard:tasks";
        public const string DashboardHouses = "dashboard:houses";
        public const string Houses = "houses:list";
        public static string HouseDevices(string houseId) => $"house:{houseId}:devices";
        public static string DeviceTypes(string deviceId) => $"device:{deviceId}:types";
    }
}
