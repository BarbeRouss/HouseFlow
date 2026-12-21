using HouseFlow.Web.Api;

namespace HouseFlow.Web.Features.Houses;

/// <summary>Display labels of the house roles (M5 member list, invitations).</summary>
public static class HouseRoleLabels
{
    /// <summary>i18n key of a house role (« Propriétaire », « Collaborateur », « Lecture seule », « Locataire »).</summary>
    public static string Key(HouseRole role) => role switch
    {
        HouseRole.Owner => "houses.owner",
        HouseRole.CollaboratorRW => "houses.collaboratorRW",
        HouseRole.Tenant => "houses.tenant",
        _ => "houses.collaboratorRO",
    };

    /// <summary>The key of a role sent as a plain string (a house summary's <c>userRole</c>); read-only when unknown.</summary>
    public static string Key(string? role) => Key(ContractValues.ToHouseRole(role) ?? HouseRole.CollaboratorRO);
}
