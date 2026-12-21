using System.Text.Json;
using HouseFlow.Web.Api;
using HouseFlow.Web.Api.Generated;
using HouseFlow.Web.Rules;

namespace HouseFlow.Web.Components;

/// <summary>
/// Live « Prochaine échéance » preview of the forms (M4, P06): the due date and status come from the API
/// (<c>POST /maintenances/preview</c>), never from a rule of the front end (ADR-004).
/// </summary>
/// <remarks>
/// <see cref="Update"/> is called with what the form stands for at every render and does nothing while it is unchanged.
/// A change waits <see cref="DebounceMs"/> ms of calm, cancels the call still in flight and ignores its late answer.
/// While a call is pending the previous values stay (<see cref="Loading"/> is true, for a discreet indicator). A call that fails
/// (error, offline, refused inputs) leaves no preview at all: typing and saving are never blocked by it.
/// </remarks>
public sealed class DuePreview : IDisposable
{
    public const int DebounceMs = 300;

    private readonly Func<IReadOnlyList<MaintenancePreviewItem>, CancellationToken, Task<List<MaintenancePreviewResult>>> _fetch;
    private readonly Action _changed;
    private readonly int _debounceMs;
    private CancellationTokenSource? _cts;
    private string? _requestKey;
    private Dictionary<string, MaintenancePreviewResult> _results = new();
    private MaintenancePreviewResult? _first;
    private bool _invalid;

    public DuePreview(
        Func<IReadOnlyList<MaintenancePreviewItem>, CancellationToken, Task<List<MaintenancePreviewResult>>> fetch,
        Action changed, int debounceMs = DebounceMs)
    {
        _fetch = fetch;
        _changed = changed;
        _debounceMs = debounceMs;
    }

    /// <summary>A call is pending (or about to start): the values shown are the previous ones.</summary>
    public bool Loading { get; private set; }

    /// <summary>The preview of the first item last answered; null when there is none (nothing to preview, error, offline).</summary>
    public MaintenancePreviewResult? First => _first;

    /// <summary>
    /// The last call was refused by the API (400: the inputs make no valid schedule). Unlike an outage (offline, 5xx), the form
    /// can say so under the field concerned.
    /// </summary>
    public bool Invalid => _invalid;

    /// <summary>The preview of an item last answered (the same inputs, whatever their position); null when there is none.</summary>
    public MaintenancePreviewResult? Find(MaintenancePreviewItem item) =>
        _results.TryGetValue(KeyOf(item), out var result) ? result : null;

    /// <summary>Asks for the preview of <paramref name="items"/>; null or empty = nothing to preview (the incomplete form).</summary>
    public void Update(IReadOnlyList<MaintenancePreviewItem>? items)
    {
        var key = items is { Count: > 0 } ? string.Join('|', items.Select(KeyOf)) + "@" + ClientDate.Format(ClientDate.Today) : null;
        if (key == _requestKey) return;
        _requestKey = key;
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;

        if (key is null)
        {
            var had = Loading || _first is not null || _results.Count > 0 || _invalid;
            Loading = false;
            _invalid = false;
            _results = new();
            _first = null;
            if (had) _changed();
            return;
        }

        _cts = new CancellationTokenSource();
        Loading = true;
        _invalid = false;
        _changed();
        _ = RunAsync(items!, _cts.Token);
    }

    private async Task RunAsync(IReadOnlyList<MaintenancePreviewItem> items, CancellationToken ct)
    {
        Dictionary<string, MaintenancePreviewResult> results = new();
        MaintenancePreviewResult? first = null;
        var invalid = false;
        try
        {
            await Task.Delay(_debounceMs, ct);
            var answer = await _fetch(items, ct);
            if (answer.Count == items.Count)
            {
                for (var i = 0; i < items.Count; i++) results[KeyOf(items[i])] = answer[i];
                first = answer[0];
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return; // superseded by a newer request (or disposed): its answer is not wanted
        }
        catch (ApiException ex) when (ex.StatusCode == 400)
        {
            invalid = true; // the API refuses these inputs: the form says so, instead of hiding the line
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or JsonException)
        {
            // Error or offline: no preview, the form stays usable.
        }

        if (ct.IsCancellationRequested) return;
        _results = results;
        _first = first;
        _invalid = invalid;
        Loading = false;
        _changed();
    }

    private static string KeyOf(MaintenancePreviewItem item) => JsonSerializer.Serialize(item);

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }
}
