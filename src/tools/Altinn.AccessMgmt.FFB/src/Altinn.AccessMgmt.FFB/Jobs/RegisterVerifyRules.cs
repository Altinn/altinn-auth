namespace Altinn.AccessMgmt.FFB.Jobs;

/// <summary>
/// The tunable rules of the register verification, kept in one place so they are easy to change.
/// </summary>
public static class RegisterVerifyRules
{
    /// <summary>
    /// Finding type: an organization has more than one holder of a role in <see cref="SingleHolderRoles"/> at once.
    /// </summary>
    public const string MultipleSingleRoles = "multiple_single_roles";

    /// <summary>
    /// Finding type: an assignment was removed within <see cref="BlipWindow"/> of being added.
    /// The window is part of the name, so another window can get a type of its own.
    /// </summary>
    public const string RoleBlips24 = "role_blips_24";

    /// <summary>
    /// How soon after being added a removed assignment counts as a blip.
    /// </summary>
    public static readonly TimeSpan BlipWindow = TimeSpan.FromHours(24);

    /// <summary>
    /// Legacy (Enhetsregisteret) codes of the roles an organization should have at most one
    /// holder of at a time.
    /// </summary>
    public static readonly IReadOnlyList<string> SingleHolderRoles = ["DAGL", "LEDE", "REVI", "REGN"];

    /// <summary>
    /// Legacy codes of the roles compared with the Enhetsregisteret roles API. Roles that describe
    /// relations between units (BEDR, AAFY, ADOS and the like) are left out: the API does not
    /// list them the same way, so comparing them would only produce noise.
    /// </summary>
    public static readonly IReadOnlyList<string> BrregComparableRoles =
    [
        "DAGL", "LEDE", "NEST", "MEDL", "VARA", "OBS", "REVI", "REGN", "KONT",
        "DTPR", "DTSO", "INNH", "KOMP", "BEST", "REPR", "BOBE", "FFØR",
    ];
}
