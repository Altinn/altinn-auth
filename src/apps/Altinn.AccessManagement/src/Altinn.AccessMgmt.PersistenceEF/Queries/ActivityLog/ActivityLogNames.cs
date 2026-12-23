namespace Altinn.AccessMgmt.PersistenceEF.Queries;

/// <summary>
/// The current name of a role, package or resource in bokmål, nynorsk and English. Nynorsk
/// and English are <see langword="null"/> when the entity has no translation.
/// </summary>
public sealed record ActivityLogNames(string Nob, string Nno, string Eng)
{
    /// <summary>
    /// Returns the name for the three-letter language code ("eng", "nno"), falling back to
    /// bokmål for bokmål, unknown codes and untranslated names.
    /// </summary>
    public string For(string languageCode) => languageCode switch
    {
        "eng" => Eng ?? Nob,
        "nno" => Nno ?? Nob,
        _ => Nob,
    };

    /// <summary>
    /// Returns true when the term is a case-insensitive substring of the name in any language.
    /// </summary>
    public bool Matches(string term)
        => Contains(Nob, term) || Contains(Nno, term) || Contains(Eng, term);

    private static bool Contains(string name, string term)
        => name is not null && name.Contains(term, StringComparison.OrdinalIgnoreCase);
}
