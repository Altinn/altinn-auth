using System.Globalization;
using Altinn.AccessMgmt.Core.Constants.Translation;

namespace Altinn.AccessMgmt.Core.Utils;

/// <summary>
/// Provides culture-aware, case-insensitive comparers for sorting translated names,
/// so that the order follows the alphabet of the requested language (e.g. Æ, Ø and Å after Z in Norwegian).
/// </summary>
/// <remarks>
/// Culture-aware sorting needs ICU. Without it (globalization-invariant mode, as in Alpine-based images),
/// creating a specific culture throws, so each comparer falls back to <see cref="StringComparer.InvariantCultureIgnoreCase"/>.
/// The sort then works as before this comparer existed, but not in the order of the language's alphabet.
/// </remarks>
public static class TranslatedNameComparer
{
    private static readonly StringComparer Bokmal = CreateOrFallback("nb-NO");
    private static readonly StringComparer Nynorsk = CreateOrFallback("nn-NO");
    private static readonly StringComparer English = CreateOrFallback("en-GB");

    /// <summary>
    /// Gets the comparer for a translation language code.
    /// </summary>
    /// <param name="languageCode">The three-letter language code used by the translation service ("nob", "nno" or "eng").</param>
    /// <returns>A comparer for the language, or the Norwegian Bokmål comparer when the code is unknown or empty.</returns>
    /// <remarks>
    /// The translation middleware already maps an unsupported Accept-Language, such as German, to "nob",
    /// so the names come back in bokmål. Sorting them with the bokmål comparer keeps the order in step
    /// with the text that is returned. The fallback here only covers callers that pass a code directly.
    /// </remarks>
    public static StringComparer ForLanguage(string languageCode)
    {
        var code = string.IsNullOrWhiteSpace(languageCode)
            ? TranslationConstants.DefaultLanguageCode
            : languageCode.Trim().ToLowerInvariant();

        return code switch
        {
            "nno" => Nynorsk,
            "eng" => English,
            _ => Bokmal,
        };
    }

    /// <summary>
    /// Creates a case-insensitive comparer for the culture, or returns
    /// <see cref="StringComparer.InvariantCultureIgnoreCase"/> when the culture is not available.
    /// </summary>
    /// <param name="cultureName">The culture name, e.g. "nb-NO".</param>
    internal static StringComparer CreateOrFallback(string cultureName)
    {
        try
        {
            return StringComparer.Create(new CultureInfo(cultureName), ignoreCase: true);
        }
        catch (CultureNotFoundException)
        {
            return StringComparer.InvariantCultureIgnoreCase;
        }
    }
}
