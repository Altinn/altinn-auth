namespace Altinn.AccessMgmt.Core.Notifications;

/// <summary>
/// The language a bankruptcy estate notification is written in, taken from the recipient's profile.
/// </summary>
public enum NotificationLanguage
{
    /// <summary>Norwegian bokmål, the default.</summary>
    Bokmal,

    /// <summary>Norwegian nynorsk.</summary>
    Nynorsk,

    /// <summary>English.</summary>
    English,
}

/// <summary>
/// The e-mail texts sent to bankruptcy estate administrators (konkursboadministratorer), in bokmål, nynorsk and
/// English. The texts are drafts from https://github.com/Altinn/altinn-auth/issues/5054. Hanne Saltnes owns the
/// final templates. The bokmål subjects are agreed; the nynorsk and English subjects are translations of them.
/// </summary>
public static class BankruptcyEstateNotificationTexts
{
    /// <summary>
    /// Maps a language code from the user's profile (<c>nb</c>, <c>nn</c> or <c>en</c>) to a
    /// <see cref="NotificationLanguage"/>. Anything else, including a missing profile, gives bokmål.
    /// </summary>
    public static NotificationLanguage FromLanguageCode(string? languageCode) =>
        languageCode?.Trim().ToLowerInvariant() switch
        {
            "nn" => NotificationLanguage.Nynorsk,
            "en" => NotificationLanguage.English,
            _ => NotificationLanguage.Bokmal,
        };

    /// <summary>
    /// Varsel 1: the recipient has been made bankruptcy estate administrator for a bostyrer. The text says how many
    /// active estates the bostyrer has, in the singular when the count is less than two.
    /// </summary>
    public static (string Subject, string Body) AdministratorAdded(NotificationLanguage language, string bostyrer, int activeEstateCount)
    {
        var name = Encode(bostyrer);
        var singular = activeEstateCount < 2;

        return language switch
        {
            NotificationLanguage.Nynorsk => (
                "Du har fått fullmakt i Altinn",
                Html(
                    "Hei,",
                    $"Du har fått fullmakt som konkursbuadministrator for bustyrar {name}. Dette betyr at du har fått tilgangspakkane:",
                    PackageList(language),
                    "på alle noverande og framtidige konkursbu som bustyraren er ansvarleg for.",
                    singular ? "I aktørlista di i Altinn vil du sjå konkursbuet du har fått. Nye konkursbu blir lagde til automatisk." : $"I aktørlista di i Altinn vil du sjå dei {activeEstateCount} konkursbua du har fått. Nye konkursbu blir lagde til automatisk.",
                    $"Du vil òg finne {name} i aktørlista di. Ved å velje hen kan du leggje til og fjerne administratorar.",
                    Closing(language))),

            NotificationLanguage.English => (
                "You have been given authorisation in Altinn",
                Html(
                    "Hello,",
                    $"You have been authorised as bankruptcy estate administrator for the trustee {name}. This means you have been given the following access packages:",
                    PackageList(language),
                    "for all current and future bankruptcy estates that the trustee is responsible for.",
                    singular ? "In your actor list in Altinn, you will see the bankruptcy estate you have been given access to. New bankruptcy estates will be added automatically." : $"In your actor list in Altinn, you will see the {activeEstateCount} bankruptcy estates you have been given access to. New bankruptcy estates will be added automatically.",
                    $"You will also find {name} in your actor list. By selecting them, you can add and remove administrators.",
                    Closing(language))),

            _ => (
                "Du har fått fullmakt i Altinn",
                Html(
                    "Hei,",
                    $"Du har fått fullmakt som konkursboadministrator for bostyrer {name}. Dette betyr at du har fått tilgangspakkene:",
                    PackageList(language),
                    "på alle nåværende og fremtidige konkursbo som bostyrer er ansvarlig for.",
                    singular ? "I aktørlisten din i Altinn vil du se konkursboet du har fått. Nye konkursbo blir lagt til automatisk." : $"I aktørlisten din i Altinn vil du se de {activeEstateCount} konkursboene du har fått. Nye konkursbo blir lagt til automatisk.",
                    $"Du vil også finne {name} i aktørlisten din. Ved å velge hen kan du legge til og fjerne administratorer.",
                    Closing(language))),
        };
    }

    /// <summary>
    /// Varsel 2: the bostyrer has a new estate in the ER import, and the recipient has been given access to it.
    /// </summary>
    public static (string Subject, string Body) EstateAccessAdded(NotificationLanguage language, string bostyrer, string? orgNumber, string estateName)
    {
        var name = Encode(bostyrer);
        var estate = $"{Encode(orgNumber)} - {Encode(estateName)}";

        return language switch
        {
            NotificationLanguage.Nynorsk => (
                "Du har fått fullmakt i Altinn",
                Html(
                    "Hei,",
                    $"Som konkursbuadministrator for {name} har du fått tilgang til eit nytt konkursbu:<br>{estate}",
                    "Her har du fått tilgangspakkane:",
                    PackageList(language),
                    Closing(language))),

            NotificationLanguage.English => (
                "You have been given authorisation in Altinn",
                Html(
                    "Hello,",
                    $"As bankruptcy estate administrator for {name}, you have been given access to a new bankruptcy estate:<br>{estate}",
                    "Here you have been given the following access packages:",
                    PackageList(language),
                    Closing(language))),

            _ => (
                "Du har fått fullmakt i Altinn",
                Html(
                    "Hei,",
                    $"Som konkursboadministrator for {name} har du fått tilgang til et nytt konkursbo:<br>{estate}",
                    "Her har du fått tilgangspakkene:",
                    PackageList(language),
                    Closing(language))),
        };
    }

    /// <summary>
    /// Varsel 3: the recipient is no longer bankruptcy estate administrator for the bostyrer.
    /// </summary>
    public static (string Subject, string Body) AdministratorRemoved(NotificationLanguage language, string bostyrer)
    {
        var name = Encode(bostyrer);

        return language switch
        {
            NotificationLanguage.Nynorsk => (
                "Du har mista fullmakt i Altinn",
                Html(
                    "Hei,",
                    $"Fullmakta di er trekt tilbake:<br>Konkursbuadministrator<br>på vegner av bustyrar {name}.",
                    "Du vil derfor ikkje lenger ha tilgang til nokon konkursbu på vegner av denne bustyraren i aktørlista di i Altinn.",
                    Closing(language))),

            NotificationLanguage.English => (
                "Your authorisation in Altinn has been revoked",
                Html(
                    "Hello,",
                    $"The following authorisation has been revoked:<br>Bankruptcy estate administrator<br>on behalf of the trustee {name}.",
                    "You will therefore no longer have access to any bankruptcy estates on behalf of this trustee in your actor list in Altinn.",
                    Closing(language))),

            _ => (
                "Du har blitt fratatt fullmakt i Altinn",
                Html(
                    "Hei,",
                    $"Du har blitt fratatt fullmakten:<br>Konkursboadministrator<br>på vegne av bostyrer {name}.",
                    "Du vil derfor ikke lenger ha tilgang til noen konkursbo på vegne av denne bostyreren i aktørlisten din i Altinn.",
                    Closing(language))),
        };
    }

    /// <summary>
    /// Varsel 3, from the ER import: the bostyrer is no longer bostyrer for an estate, so the recipient has lost
    /// access to it.
    /// </summary>
    public static (string Subject, string Body) EstateAccessRemoved(NotificationLanguage language, string bostyrer, string? orgNumber, string estateName)
    {
        var name = Encode(bostyrer);
        var estate = $"{Encode(orgNumber)} - {Encode(estateName)}";

        return language switch
        {
            NotificationLanguage.Nynorsk => (
                "Du har mista fullmakt i Altinn",
                Html(
                    "Hei,",
                    $"{name} er ikkje lenger bustyrar for:<br>{estate}",
                    "Du vil derfor ikkje lenger ha tilgang til dette konkursbuet i Altinn.",
                    Closing(language))),

            NotificationLanguage.English => (
                "Your authorisation in Altinn has been revoked",
                Html(
                    "Hello,",
                    $"{name} is no longer the trustee for:<br>{estate}",
                    "You will therefore no longer have access to this bankruptcy estate in Altinn.",
                    Closing(language))),

            _ => (
                "Du har blitt fratatt fullmakt i Altinn",
                Html(
                    "Hei,",
                    $"{name} er ikke lenger bostyrer for:<br>{estate}",
                    "Du vil derfor ikke lenger ha tilgang til dette konkursboet i Altinn.",
                    Closing(language))),
        };
    }

    private static string PackageList(NotificationLanguage language) => language switch
    {
        NotificationLanguage.Nynorsk => "<ul><li>Konkursbu lesetilgang</li><li>Konkursbu skrivetilgang</li><li>Hovudadministrator</li></ul>",
        NotificationLanguage.English => "<ul><li>Bankruptcy estate read access</li><li>Bankruptcy estate write access</li><li>Main administrator</li></ul>",
        _ => "<ul><li>Konkursbo lesetilgang</li><li>Konkursbo skrivetilgang</li><li>Hovedadministrator</li></ul>",
    };

    private static string Closing(NotificationLanguage language) => language switch
    {
        NotificationLanguage.Nynorsk => "<p>Med venleg helsing,<br>Altinn</p>\n<em>Denne meldinga er automatisk generert. Svar til denne adressa blir ikkje behandla.</em>",
        NotificationLanguage.English => "<p>Kind regards,<br>Altinn</p>\n<em>This message was generated automatically. Replies to this address will not be processed.</em>",
        _ => "<p>Med vennlig hilsen,<br>Altinn</p>\n<em>Denne meldingen er automatisk generert. Svar til denne adressen vil ikke bli behandlet.</em>",
    };

    /// <summary>
    /// Joins the parts into the e-mail body. Parts that are already HTML (lists and the closing) are kept as they
    /// are; every other part becomes a paragraph.
    /// </summary>
    private static string Html(params string[] parts) =>
        string.Join("\n", parts.Select(part => part.StartsWith('<') ? part : $"<p>{part}</p>"));

    /// <summary>
    /// Escapes the characters that have a meaning in HTML. Unlike <c>WebUtility.HtmlEncode</c> it keeps letters such
    /// as æ, ø and å as they are.
    /// </summary>
    private static string Encode(string? value) =>
        (value ?? string.Empty)
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&#39;");
}
