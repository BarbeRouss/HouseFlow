namespace HouseFlow.IntegrationTests.Authorization;

/// <summary>
/// The nine actors of the REST authorization matrix (#529). The first eight reach a house or the API as
/// a person or a key; the ninth is the platform administrator, who only matters for <c>/admin/*</c>.
/// </summary>
public enum Actor
{
    Owner,
    CollaboratorRO,
    CollaboratorRW,
    /// <summary>A tenant with the rights a new tenant gets: can log interventions, cannot see costs.</summary>
    Tenant,
    /// <summary>A signed-in user (JWT) with no link to the house under test. On the operations that only concern the signed-in user, it is « the connected user ».</summary>
    NonMember,
    Anonymous,
    /// <summary>A <c>ReadOnly</c> API key of the owner of the house under test.</summary>
    ApiKeyReadOnly,
    /// <summary>A <c>ReadWrite</c> API key of the owner of the house under test.</summary>
    ApiKeyReadWrite,
    /// <summary>A platform administrator (JWT) who is not a member of the house under test.</summary>
    PlatformAdmin
}

/// <summary>The three families of operations; they decide which actors make sense.</summary>
public enum Family
{
    /// <summary>Tied to a house (directly or through a device, maintenance, intervention, member or invitation id): the four house roles apply.</summary>
    House,
    /// <summary>Tied to the signed-in user only (or to the platform administration): the house roles do not apply.</summary>
    User,
    /// <summary>Public or by token: the credential, when there is one, is not what decides.</summary>
    Public
}

/// <summary>What the rule says an actor gets on an operation. A cell is never empty: it is one of these three.</summary>
public abstract record Expect
{
    /// <summary>The exact HTTP status the rule gives.</summary>
    public sealed record Status(int Code) : Expect;

    /// <summary>The actor does not exist for this operation; the reason says why.</summary>
    public sealed record NotApplicable(string Reason) : Expect;

    /// <summary>
    /// The rule gives <paramref name="Code"/> but the code of the API does not (yet): a gap, tracked by an issue.
    /// The cell keeps the value the RULE expects, never the value obtained.
    /// </summary>
    public sealed record KnownGap(int Code, int Issue, string Reason) : Expect;

    public static Expect Is(int code) => new Status(code);
    public static Expect NA(string reason) => new NotApplicable(reason);
    public static Expect Gap(int code, int issue, string reason) => new KnownGap(code, issue, reason);
}

/// <summary>What an actor sends: a JWT or an API key (never both), or nothing.</summary>
public sealed record Credentials(string? Jwt = null, string? ApiKey = null)
{
    public static readonly Credentials None = new();
}

/// <summary>A request ready to send, with the credentials of the actor it is sent as.</summary>
public sealed record Prepared(HttpMethod Method, string Url, Credentials Credentials, object? Body = null, string? Cookie = null);

/// <summary>The ids an operation's URL is built from.</summary>
public sealed record Ids(Guid House, Guid Device, Guid Maintenance, Guid Intervention, Guid Member, Guid Invitation, string Token)
{
    /// <summary>Ids that exist nowhere: what « an unknown identifier » means for every family of operations.</summary>
    public static Ids Unknown() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)).ToLowerInvariant());
}

/// <summary>What a per-case house must contain beyond the house itself.</summary>
[Flags]
public enum Needs
{
    None = 0,
    Device = 1,
    Maintenance = 2,
    Intervention = 4,
    /// <summary>A second tenant (the « target » of the member operations) who has joined the house.</summary>
    Member = 8,
    /// <summary>A pending tenant invitation created by the owner.</summary>
    Invitation = 16
}

/// <summary>
/// One operation of the contract (method + path) with, for each of the nine actors, what the rule expects,
/// and how to build the request an actor sends.
/// </summary>
public sealed record Row(
    string Method,
    string Path,
    Family Family,
    string Rule,
    IReadOnlyDictionary<Actor, Expect> Expectations,
    Func<MatrixWorld, Actor, Task<Prepared>> Prepare,
    Func<MatrixWorld, Task<Prepared>>? PrepareUnknownId = null)
{
    public string Key => $"{Method} {Path}";
    public string CaseKey(Actor actor) => $"{Key} × {actor}";
}
