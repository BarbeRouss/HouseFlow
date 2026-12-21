using HouseFlow.Web.Api.Generated;

namespace HouseFlow.Web.Api;

// What the front needs beyond the contract: display states and derived values. None of these redefines a type of
// specs/openapi.yaml (the contract's types are generated, Api/Generated/ApiClient.g.cs).

/// <summary>Fichier d'export renvoyé par GET /users/me/export (RGPD Art. 15 + 20).</summary>
public sealed class DataExportFile
{
    public byte[] Content { get; set; } = [];
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "application/octet-stream";
}

/// <summary>Values the UI derives from the generated types.</summary>
public static class ContractExtensions
{
    /// <summary>Maintenances with a status: the total of « {UpToDateCount}/… à jour » (up to date + pending + overdue).</summary>
    public static int StatusTotal(this Dashboard dashboard) => dashboard.UpToDateCount + dashboard.PendingCount + dashboard.OverdueCount;
}
