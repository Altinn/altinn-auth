using System.Globalization;
using Altinn.AccessMgmt.Core.Constants.Translation;

namespace Altinn.AccessMgmt.Core.Utils;

/// <summary>
/// Provides culture-aware, case-insensitive comparers for sorting translated names,
/// so that the order follows the alphabet of the requested language (e.g. Æ, Ø and Å after Z in Norwegian).
/// </summary>
public static class TranslatedNameComparer
{
    private static readonly StringComparer Bokmal = StringComparer.Create(new CultureInfo("nb-NO"), ignoreCase: true);
    private static readonly StringComparer Nynorsk = StringComparer.Create(new CultureInfo("nn-NO"), ignoreCase: true);
    private static readonly StringComparer English = StringComparer.Create(new CultureInfo("en-GB"), ignoreCase: true);

    /// <summary>
    /// Gets the comparer for a translation language code.
    /// </summary>
    /// <param name="languageCode">The three-letter language code used by the translation service ("nob", "nno" or "eng").</param>
    /// <returns>A comparer for the language, or the Norwegian Bokmål comparer when the code is unknown or empty.</returns>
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
}
