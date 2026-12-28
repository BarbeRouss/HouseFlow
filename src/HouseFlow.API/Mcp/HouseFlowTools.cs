using System.ComponentModel;
using System.Globalization;
using HouseFlow.API.Configuration;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using HouseFlow.Application.OAuth;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace HouseFlow.API.Mcp;

/// <summary>
/// Tools over the user's household data: read-only ones (<c>houses:read</c>) and the writing ones
/// (<c>houses:write</c>: log/correct an intervention, add/change a device; never destructive: no deletion through MCP). Their descriptions are read by the LLM: they say
/// what each tool returns and how to chain them (ids come from the previous call). Lists are
/// paginated (<c>limit</c>/<c>offset</c>) to keep answers small.
/// </summary>
[McpServerToolType]
public sealed class HouseFlowTools
{
    public const int DefaultLimit = 25;
    public const int MaxLimit = 50;

    /// <summary>Description of the optional <c>today</c> argument of the tools that compute a status or check a date.</summary>
    private const string TodayDescription =
        "The user's local date, yyyy-MM-dd, used to compute statuses and to refuse a date in the future. " +
        "Omit it to use today's UTC date; a date more than 2 days from the UTC date is refused.";

    /// <summary>
    /// What the <c>status</c> values mean, appended to the tools that return one (#513). The server decides them; the
    /// client only reads them.
    /// </summary>
    private const string StatusesDescription =
        "Each maintenance has a status: overdue, pending (due soon), up_to_date, to_fill (a period but no intervention " +
        "recorded yet: no due date) or no_period (no period: no due date); daysUntilDue is the number of days to the due " +
        "date (negative when late, 0 on the day). A device, a house has the worst of overdue > pending > up_to_date, else " +
        "to_fill, else no_period, else none (no maintenance), with a count per status. An archived device (decommissioned, \"archivedAt\" set) " +
        "keeps its history but has the status none for itself and its maintenances (no due date) and counts in no status, counter or house list.";

    private readonly McpCaller _caller;
    private readonly RequestBusinessDate _businessDate;
    private readonly IHouseService _houses;
    private readonly IDeviceService _devices;
    private readonly IMaintenanceService _maintenance;

    public HouseFlowTools(McpCaller caller, RequestBusinessDate businessDate, IHouseService houses, IDeviceService devices, IMaintenanceService maintenance)
    {
        _caller = caller;
        _businessDate = businessDate;
        _houses = houses;
        _devices = devices;
        _maintenance = maintenance;
    }

    public sealed record Page<T>(IReadOnlyList<T> Items, int Total, int Offset, bool HasMore);

    private static Page<T> Paginate<T>(IEnumerable<T> source, int? limit, int? offset)
    {
        var all = source.ToList();
        var take = Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);
        var skip = Math.Max(offset ?? 0, 0);
        return new Page<T>([.. all.Skip(skip).Take(take)], all.Count, skip, skip + take < all.Count);
    }

    /// <summary>What an id parameter designates: it drives the not-found message, so the model knows what to look up.</summary>
    private enum Target { House, Device, Maintenance, Intervention }

    /// <summary>Applies the <c>today</c> argument of a tool (a tool call carries no query string); a refused value is reported to the model.</summary>
    private void UseToday(string? today)
    {
        try
        {
            _businessDate.Use(today);
        }
        catch (InvalidOperationException e)
        {
            throw new McpException(e.Message);
        }
    }

    private static string NotFoundMessage(Target target) => target switch
    {
        Target.House => "House not found, or you have no access to it. Call list_houses to get valid ids.",
        Target.Device => "Device not found, or you have no access to it. Call list_devices to get valid ids.",
        Target.Maintenance => "Maintenance not found, or you have no access to it. Call get_device to get valid ids.",
        Target.Intervention => "Intervention not found, or you have no access to it. Call list_interventions to get valid ids.",
        _ => throw new ArgumentOutOfRangeException(nameof(target))
    };

    private static McpException NotFound(Target target) => new(NotFoundMessage(target));

    /// <summary>
    /// A house or device the user cannot see is reported exactly like one that does not exist, as the
    /// REST API does: no way to probe for other households' ids.
    /// </summary>
    private static async Task<object> Guarded(Target target, Func<Task<object>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception e) when (e is UnauthorizedAccessException or KeyNotFoundException)
        {
            throw NotFound(target);
        }
    }

    [McpServerTool(Name = "list_houses", Title = "List houses", ReadOnly = true, Destructive = false), Description(
        "Lists the houses the user can access (owned or shared with them), with their maintenance status, " +
        "worst status first. " + StatusesDescription + " " +
        "Start here: the returned house ids are needed by the other tools.")]
    public async Task<object> ListHouses(
        [Description("Maximum number of houses to return (1-50, default 25).")] int? limit = null,
        [Description("Number of houses to skip, for paging.")] int? offset = null,
        [Description(TodayDescription)] string? today = null,
        CancellationToken cancellationToken = default)
    {
        var userId = await _caller.BeginAsync("list_houses", OAuthScopes.HousesRead, cancellationToken);
        UseToday(today);
        var result = await _houses.GetUserHousesAsync(userId);
        return new { Houses = Paginate(result.Houses, limit, offset) };
    }

    [McpServerTool(Name = "get_house", Title = "Get house", ReadOnly = true, Destructive = false), Description(
        "Details of one house (address, status, devices with their status, worst status first). " + StatusesDescription +
        " Use an id from list_houses.")]
    public async Task<object> GetHouse(
        [Description("Id of the house.")] Guid houseId,
        [Description(TodayDescription)] string? today = null,
        CancellationToken cancellationToken = default)
    {
        var userId = await _caller.BeginAsync("get_house", OAuthScopes.HousesRead, cancellationToken);
        UseToday(today);
        return await Guarded(Target.House, async () => await _houses.GetHouseDetailAsync(houseId, userId)
            ?? throw new KeyNotFoundException());
    }

    [McpServerTool(Name = "list_devices", Title = "List devices", ReadOnly = true, Destructive = false), Description(
        "Lists the devices (boiler, heat pump, roof...) of a house with their maintenance status, worst status first. " +
        "Archived devices are left out unless includeArchived is true (they then come after the active ones, most recently archived first). " +
        StatusesDescription + " Use a house id from list_houses.")]
    public async Task<object> ListDevices(
        [Description("Id of the house.")] Guid houseId,
        [Description("Maximum number of devices to return (1-50, default 25).")] int? limit = null,
        [Description("Number of devices to skip, for paging.")] int? offset = null,
        [Description(TodayDescription)] string? today = null,
        [Description("true to also list the archived devices, after the active ones. Default false.")] bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var userId = await _caller.BeginAsync("list_devices", OAuthScopes.HousesRead, cancellationToken);
        UseToday(today);
        return await Guarded(Target.House, async () =>
        {
            var house = await _houses.GetHouseDetailAsync(houseId, userId, includeArchived) ?? throw new KeyNotFoundException();
            return Paginate(house.Devices.Concat(house.ArchivedDevices ?? []), limit, offset);
        });
    }

    [McpServerTool(Name = "get_device", Title = "Get device", ReadOnly = true, Destructive = false), Description(
        "Details of one device: its maintenances (what must be done and how often: intervalMonths is the number of months between two due dates, null for a one-off maintenance without period) and their next due dates, " +
        "those with a due date first (nearest first), then to_fill, then no_period. " + StatusesDescription +
        " Use a device id from list_devices.")]
    public async Task<object> GetDevice(
        [Description("Id of the device.")] Guid deviceId,
        [Description(TodayDescription)] string? today = null,
        CancellationToken cancellationToken = default)
    {
        var userId = await _caller.BeginAsync("get_device", OAuthScopes.HousesRead, cancellationToken);
        UseToday(today);
        return await Guarded(Target.Device, async () => await _devices.GetDeviceDetailAsync(deviceId, userId)
            ?? throw new KeyNotFoundException());
    }

    [McpServerTool(Name = "list_interventions", Title = "List interventions", ReadOnly = true, Destructive = false), Description(
        "History of the interventions already carried out on a device (date, cost, provider, notes), " +
        "most recent first, with the total spent. Use a device id from list_devices.")]
    public async Task<object> ListInterventions(
        [Description("Id of the device.")] Guid deviceId,
        [Description("Maximum number of interventions to return (1-50, default 25).")] int? limit = null,
        [Description("Number of interventions to skip, for paging.")] int? offset = null,
        CancellationToken cancellationToken = default)
    {
        var userId = await _caller.BeginAsync("list_interventions", OAuthScopes.HousesRead, cancellationToken);
        return await Guarded(Target.Device, async () =>
        {
            var history = await _maintenance.GetDeviceInterventionsAsync(deviceId, userId);
            return (object)new { history.TotalSpent, Interventions = Paginate(history.Interventions, limit, offset) };
        });
    }

    [McpServerTool(Name = "list_due_dates", Title = "List due dates", ReadOnly = true, Destructive = false), Description(
        "The due dates of the maintenances to handle (overdue or pending) across all the user's houses, overdue ones first, " +
        "with the number of overdue and pending ones. Each one has its status and daysUntilDue (negative when late, 0 on the day).")]
    public async Task<object> ListDueDates(
        [Description("Maximum number of due dates to return (1-50, default 25).")] int? limit = null,
        [Description(TodayDescription)] string? today = null,
        CancellationToken cancellationToken = default)
    {
        var userId = await _caller.BeginAsync("list_due_dates", OAuthScopes.HousesRead, cancellationToken);
        UseToday(today);
        var dashboard = await _maintenance.GetDashboardAsync(userId);
        // Same shape as before (dueDates, overdueCount, pendingCount): the dashboard's tasks are the same list, in the same order.
        return new
        {
            DueDates = dashboard.Tasks.Take(Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit)).ToList(),
            dashboard.OverdueCount,
            dashboard.PendingCount,
        };
    }

    public const int MaxProviderLength = 200;
    public const int MaxNotesLength = 2000;
    public const int MaxNameLength = 200;
    public const decimal MaxCost = 1_000_000m;

    // The model may hallucinate arguments, and the REST API's validation attributes do not run on a direct service
    // call: the same limits are enforced here, for every write tool.
    private static DateOnly ParseDay(string value, string field)
    {
        if (!DateOnly.TryParseExact(value, BusinessDates.Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            throw new McpException($"'{field}' must be a calendar day formatted yyyy-MM-dd.");
        return day;
    }

    private static void CheckCost(decimal? cost)
    {
        if (cost is < 0 or > MaxCost)
            throw new McpException($"'cost' must be between 0 and {MaxCost:N0} euros.");
    }

    private static void CheckLength(string? value, string field, int max)
    {
        if (value is not null && value.Length > max)
            throw new McpException($"'{field}' is limited to {max} characters.");
    }

    private static void CheckRequired(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new McpException($"'{field}' is required.");
    }

    /// <summary>A business rule of the service (e.g. date in the future) is reported to the model as is.</summary>
    private static async Task<object> Guarded(Target target, Func<Task<object>> call, bool businessRules)
    {
        try
        {
            return await Guarded(target, call);
        }
        catch (InvalidOperationException e) when (businessRules)
        {
            throw new McpException(e.Message);
        }
    }

    [McpServerTool(Name = "log_intervention", Title = "Log an intervention", ReadOnly = false, Destructive = false, Idempotent = false), Description(
        "Records an intervention that was carried out (e.g. a boiler service done yesterday). " +
        "Needs the id of the maintenance from get_device (what was done on which device). " +
        "Creates a new entry each time it is called: check list_interventions first rather than calling it twice. " +
        "Only call it for an intervention the user actually told you about; never guess the date, cost or provider.")]
    public async Task<object> LogIntervention(
        [Description("Id of the maintenance (from get_device) the intervention belongs to.")] Guid maintenanceId,
        [Description("Day the intervention was carried out, yyyy-MM-dd, in the user's calendar. Not in the future.")] string date,
        [Description("Cost in euros, 0 to 1,000,000. Omit if unknown.")] decimal? cost = null,
        [Description("Name of the provider (max 200 characters). Omit if unknown.")] string? provider = null,
        [Description("Notes (max 2000 characters). Omit if none.")] string? notes = null,
        [Description(TodayDescription)] string? today = null,
        CancellationToken cancellationToken = default)
    {
        var userId = await _caller.BeginAsync("log_intervention", OAuthScopes.HousesWrite, cancellationToken);
        UseToday(today);

        var day = ParseDay(date, "date");
        CheckCost(cost);
        CheckLength(provider, "provider", MaxProviderLength);
        CheckLength(notes, "notes", MaxNotesLength);

        var request = new CreateInterventionRequestDto(cost, day, notes, provider);
        return await Guarded(Target.Maintenance, async () => await _maintenance.CreateInterventionAsync(maintenanceId, request, userId), businessRules: true);
    }

    [McpServerTool(Name = "update_intervention", Title = "Update an intervention", ReadOnly = false, Destructive = false, Idempotent = true), Description(
        "Corrects an intervention already recorded (wrong date, cost, provider or notes). " +
        "Needs the device id and the intervention id, both from list_interventions. " +
        "Only the fields you pass are changed; the others keep their value. To empty the provider or the notes, pass an " +
        "empty string; a cost cannot be removed, only changed. " +
        "Only call it for a correction the user actually asked for; never guess a value.")]
    public async Task<object> UpdateIntervention(
        [Description("Id of the device the intervention belongs to (from list_devices).")] Guid deviceId,
        [Description("Id of the intervention (from list_interventions).")] Guid interventionId,
        [Description("New day, yyyy-MM-dd, in the user's calendar. Not in the future. Omit to keep it.")] string? date = null,
        [Description("New cost in euros, 0 to 1,000,000. Omit to keep it.")] decimal? cost = null,
        [Description("New provider name (max 200 characters); empty string to clear. Omit to keep it.")] string? provider = null,
        [Description("New notes (max 2000 characters); empty string to clear. Omit to keep them.")] string? notes = null,
        [Description(TodayDescription)] string? today = null,
        CancellationToken cancellationToken = default)
    {
        var userId = await _caller.BeginAsync("update_intervention", OAuthScopes.HousesWrite, cancellationToken);
        UseToday(today);

        DateOnly? day = date is null ? null : ParseDay(date, "date");
        CheckCost(cost);
        CheckLength(provider, "provider", MaxProviderLength);
        CheckLength(notes, "notes", MaxNotesLength);
        if (day is null && cost is null && provider is null && notes is null)
            throw new McpException("Pass at least one of 'date', 'cost', 'provider' or 'notes' to change.");

        return await Guarded(Target.Device, async () =>
        {
            // The service replaces every optional field: start from the current values so that an omitted
            // argument means "unchanged", whatever the model forgot to repeat. The history is access-checked.
            var history = await _maintenance.GetDeviceInterventionsAsync(deviceId, userId);
            var current = history.Interventions.FirstOrDefault(i => i.Id == interventionId)
                ?? throw NotFound(Target.Intervention);
            var request = new UpdateInterventionRequestDto(
                day,
                cost ?? current.Cost,
                provider ?? current.Provider,
                notes ?? current.Notes);
            return await _maintenance.UpdateInterventionAsync(interventionId, request, userId)
                ?? throw NotFound(Target.Intervention);
        }, businessRules: true);
    }

    [McpServerTool(Name = "create_device", Title = "Add a device", ReadOnly = false, Destructive = false, Idempotent = false), Description(
        "Adds a device (boiler, heat pump, smoke detector...) to a house. Use a house id from list_houses. " +
        "Creates a new device each time it is called: check list_devices first rather than calling it twice. " +
        "'type' is the kind of device, e.g. \"Chaudière Gaz\", \"Pompe à Chaleur\", \"VMC\" or \"Autre\". " +
        "The device starts without any maintenance: those are added in the HouseFlow app. " +
        "Only call it for a device the user actually told you about.")]
    public async Task<object> CreateDevice(
        [Description("Id of the house (from list_houses).")] Guid houseId,
        [Description("Name of the device (1-200 characters), e.g. \"Chaudière cuisine\".")] string name,
        [Description("Kind of device (e.g. \"Chaudière Gaz\", \"VMC\", \"Autre\"), max 200 characters.")] string type,
        [Description("Brand (max 200 characters). Omit if unknown.")] string? brand = null,
        [Description("Model (max 200 characters). Omit if unknown.")] string? model = null,
        [Description("Installation day, yyyy-MM-dd. Omit if unknown.")] string? installDate = null,
        CancellationToken cancellationToken = default)
    {
        var userId = await _caller.BeginAsync("create_device", OAuthScopes.HousesWrite, cancellationToken);

        CheckRequired(name, "name");
        CheckRequired(type, "type");
        CheckLength(name, "name", MaxNameLength);
        CheckLength(type, "type", MaxNameLength);
        CheckLength(brand, "brand", MaxNameLength);
        CheckLength(model, "model", MaxNameLength);
        DateOnly? installed = installDate is null ? null : ParseDay(installDate, "installDate");

        var request = new CreateDeviceRequestDto(brand, installed, null, model, name.Trim(), type.Trim());
        return await Guarded(Target.House, async () => await _devices.CreateDeviceAsync(houseId, request, userId));
    }

    [McpServerTool(Name = "update_device", Title = "Update a device", ReadOnly = false, Destructive = false, Idempotent = true), Description(
        "Changes the name, type, brand, model or installation day of a device (refused for an archived device). Use a device id from list_devices. " +
        "Only the fields you pass are changed; the others keep their value. To empty the brand or the model, pass an " +
        "empty string. Only call it for a change the user actually asked for.")]
    public async Task<object> UpdateDevice(
        [Description("Id of the device (from list_devices).")] Guid deviceId,
        [Description("New name (1-200 characters). Omit to keep it.")] string? name = null,
        [Description("New kind of device (max 200 characters). Omit to keep it.")] string? type = null,
        [Description("New brand (max 200 characters); empty string to clear. Omit to keep it.")] string? brand = null,
        [Description("New model (max 200 characters); empty string to clear. Omit to keep it.")] string? model = null,
        [Description("New installation day, yyyy-MM-dd. Omit to keep it.")] string? installDate = null,
        CancellationToken cancellationToken = default)
    {
        var userId = await _caller.BeginAsync("update_device", OAuthScopes.HousesWrite, cancellationToken);

        if (name is not null) CheckRequired(name, "name");
        if (type is not null) CheckRequired(type, "type");
        CheckLength(name, "name", MaxNameLength);
        CheckLength(type, "type", MaxNameLength);
        CheckLength(brand, "brand", MaxNameLength);
        CheckLength(model, "model", MaxNameLength);
        DateOnly? installed = installDate is null ? null : ParseDay(installDate, "installDate");
        if (name is null && type is null && brand is null && model is null && installed is null)
            throw new McpException("Pass at least one of 'name', 'type', 'brand', 'model' or 'installDate' to change.");

        return await Guarded(Target.Device, async () =>
        {
            // The service replaces brand, model and install day: start from the current values (access-checked).
            var current = await _devices.GetDeviceDetailAsync(deviceId, userId) ?? throw new KeyNotFoundException();
            var request = new UpdateDeviceRequestDto(
                brand ?? current.Brand,
                installed ?? current.InstallDate,
                model ?? current.Model,
                name?.Trim(),
                type?.Trim());
            return await _devices.UpdateDeviceAsync(deviceId, request, userId) ?? throw new KeyNotFoundException();
        }, businessRules: true); // an archived device refuses the change (409) and the model is told why
    }
}
