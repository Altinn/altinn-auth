using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;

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
    /// active estates the bostyrer has: in the plural with the count from two, in the singular for one. With none, it
    /// says that the recipient has no estate yet and gets new estates as they come.
    /// </summary>
    public static (string Subject, string Body) AdministratorAdded(NotificationLanguage language, string bostyrer, int activeEstateCount)
    {
        return language switch
        {
            NotificationLanguage.Nynorsk => (
                "Du har fått fullmakt i Altinn",
                new EmailBody()
                    .Paragraph("Hei,")
                    .Paragraph($"Du har fått fullmakt som konkursbuadministrator for bustyrar {bostyrer}. Dette betyr at du har fått tilgangspakkane:")
                    .List(Packages(language))
                    .Paragraph("på alle noverande og framtidige konkursbu som bustyraren er ansvarleg for.")
                    .Paragraph(activeEstateCount switch
                    {
                        0 => "I aktørlista di i Altinn vil du førebels ikkje sjå nokon konkursbu, fordi bustyraren ikkje har aktive konkursbu no. Nye konkursbu blir lagde til automatisk etter kvart som dei kjem.",
                        1 => "I aktørlista di i Altinn vil du sjå konkursbuet du har fått. Nye konkursbu blir lagde til automatisk.",
                        _ => $"I aktørlista di i Altinn vil du sjå dei {activeEstateCount} konkursbua du har fått. Nye konkursbu blir lagde til automatisk.",
                    })
                    .Paragraph($"Du vil òg finne {bostyrer} i aktørlista di. Ved å velje hen kan du leggje til og fjerne administratorar.")
                    .Closing(language)
                    .ToString()),

            NotificationLanguage.English => (
                "You have been given authorisation in Altinn",
                new EmailBody()
                    .Paragraph("Hello,")
                    .Paragraph($"You have been authorised as bankruptcy estate administrator for the trustee {bostyrer}. This means you have been given the following access packages:")
                    .List(Packages(language))
                    .Paragraph("for all current and future bankruptcy estates that the trustee is responsible for.")
                    .Paragraph(activeEstateCount switch
                    {
                        0 => "In your actor list in Altinn, you will not see any bankruptcy estates yet, because the trustee has no active bankruptcy estates at the moment. New bankruptcy estates will be added automatically as they come.",
                        1 => "In your actor list in Altinn, you will see the bankruptcy estate you have been given access to. New bankruptcy estates will be added automatically.",
                        _ => $"In your actor list in Altinn, you will see the {activeEstateCount} bankruptcy estates you have been given access to. New bankruptcy estates will be added automatically.",
                    })
                    .Paragraph($"You will also find {bostyrer} in your actor list. By selecting them, you can add and remove administrators.")
                    .Closing(language)
                    .ToString()),

            _ => (
                "Du har fått fullmakt i Altinn",
                new EmailBody()
                    .Paragraph("Hei,")
                    .Paragraph($"Du har fått fullmakt som konkursboadministrator for bostyrer {bostyrer}. Dette betyr at du har fått tilgangspakkene:")
                    .List(Packages(language))
                    .Paragraph("på alle nåværende og fremtidige konkursbo som bostyrer er ansvarlig for.")
                    .Paragraph(activeEstateCount switch
                    {
                        0 => "I aktørlisten din i Altinn vil du foreløpig ikke se noen konkursbo, fordi bostyrer ikke har aktive konkursbo nå. Nye konkursbo blir lagt til automatisk etter hvert som de kommer.",
                        1 => "I aktørlisten din i Altinn vil du se konkursboet du har fått. Nye konkursbo blir lagt til automatisk.",
                        _ => $"I aktørlisten din i Altinn vil du se de {activeEstateCount} konkursboene du har fått. Nye konkursbo blir lagt til automatisk.",
                    })
                    .Paragraph($"Du vil også finne {bostyrer} i aktørlisten din. Ved å velge hen kan du legge til og fjerne administratorer.")
                    .Closing(language)
                    .ToString()),
        };
    }

    /// <summary>
    /// Varsel 2: the bostyrer has a new estate in the ER import, and the recipient has been given access to it.
    /// </summary>
    public static (string Subject, string Body) EstateAccessAdded(NotificationLanguage language, string bostyrer, string? orgNumber, string estateName)
    {
        var estate = $"{orgNumber} - {estateName}";

        return language switch
        {
            NotificationLanguage.Nynorsk => (
                "Du har fått fullmakt i Altinn",
                new EmailBody()
                    .Paragraph("Hei,")
                    .Paragraph($"Som konkursbuadministrator for {bostyrer} har du fått tilgang til eit nytt konkursbu:", estate)
                    .Paragraph("Her har du fått tilgangspakkane:")
                    .List(Packages(language))
                    .Closing(language)
                    .ToString()),

            NotificationLanguage.English => (
                "You have been given authorisation in Altinn",
                new EmailBody()
                    .Paragraph("Hello,")
                    .Paragraph($"As bankruptcy estate administrator for {bostyrer}, you have been given access to a new bankruptcy estate:", estate)
                    .Paragraph("Here you have been given the following access packages:")
                    .List(Packages(language))
                    .Closing(language)
                    .ToString()),

            _ => (
                "Du har fått fullmakt i Altinn",
                new EmailBody()
                    .Paragraph("Hei,")
                    .Paragraph($"Som konkursboadministrator for {bostyrer} har du fått tilgang til et nytt konkursbo:", estate)
                    .Paragraph("Her har du fått tilgangspakkene:")
                    .List(Packages(language))
                    .Closing(language)
                    .ToString()),
        };
    }

    /// <summary>
    /// Varsel 3: the recipient is no longer bankruptcy estate administrator for the bostyrer.
    /// </summary>
    public static (string Subject, string Body) AdministratorRemoved(NotificationLanguage language, string bostyrer)
    {
        return language switch
        {
            NotificationLanguage.Nynorsk => (
                "Du har mista fullmakt i Altinn",
                new EmailBody()
                    .Paragraph("Hei,")
                    .Paragraph("Fullmakta di er trekt tilbake:", "Konkursbuadministrator", $"på vegner av bustyrar {bostyrer}.")
                    .Paragraph("Du vil derfor ikkje lenger ha tilgang til nokon konkursbu på vegner av denne bustyraren i aktørlista di i Altinn.")
                    .Closing(language)
                    .ToString()),

            NotificationLanguage.English => (
                "Your authorisation in Altinn has been revoked",
                new EmailBody()
                    .Paragraph("Hello,")
                    .Paragraph("The following authorisation has been revoked:", "Bankruptcy estate administrator", $"on behalf of the trustee {bostyrer}.")
                    .Paragraph("You will therefore no longer have access to any bankruptcy estates on behalf of this trustee in your actor list in Altinn.")
                    .Closing(language)
                    .ToString()),

            _ => (
                "Du har blitt fratatt fullmakt i Altinn",
                new EmailBody()
                    .Paragraph("Hei,")
                    .Paragraph("Du har blitt fratatt fullmakten:", "Konkursboadministrator", $"på vegne av bostyrer {bostyrer}.")
                    .Paragraph("Du vil derfor ikke lenger ha tilgang til noen konkursbo på vegne av denne bostyreren i aktørlisten din i Altinn.")
                    .Closing(language)
                    .ToString()),
        };
    }

    /// <summary>
    /// Varsel 3, from the ER import: the bostyrer is no longer bostyrer for an estate, so the recipient has lost
    /// access to it.
    /// </summary>
    public static (string Subject, string Body) EstateAccessRemoved(NotificationLanguage language, string bostyrer, string? orgNumber, string estateName)
    {
        var estate = $"{orgNumber} - {estateName}";

        return language switch
        {
            NotificationLanguage.Nynorsk => (
                "Du har mista fullmakt i Altinn",
                new EmailBody()
                    .Paragraph("Hei,")
                    .Paragraph($"{bostyrer} er ikkje lenger bustyrar for:", estate)
                    .Paragraph("Du vil derfor ikkje lenger ha tilgang til dette konkursbuet i Altinn.")
                    .Closing(language)
                    .ToString()),

            NotificationLanguage.English => (
                "Your authorisation in Altinn has been revoked",
                new EmailBody()
                    .Paragraph("Hello,")
                    .Paragraph($"{bostyrer} is no longer the trustee for:", estate)
                    .Paragraph("You will therefore no longer have access to this bankruptcy estate in Altinn.")
                    .Closing(language)
                    .ToString()),

            _ => (
                "Du har blitt fratatt fullmakt i Altinn",
                new EmailBody()
                    .Paragraph("Hei,")
                    .Paragraph($"{bostyrer} er ikke lenger bostyrer for:", estate)
                    .Paragraph("Du vil derfor ikke lenger ha tilgang til dette konkursboet i Altinn.")
                    .Closing(language)
                    .ToString()),
        };
    }

    private static string[] Packages(NotificationLanguage language) => language switch
    {
        NotificationLanguage.Nynorsk => ["Konkursbu lesetilgang", "Konkursbu skrivetilgang", "Hovudadministrator"],
        NotificationLanguage.English => ["Bankruptcy estate read access", "Bankruptcy estate write access", "Main administrator"],
        _ => ["Konkursbo lesetilgang", "Konkursbo skrivetilgang", "Hovedadministrator"],
    };

    /// <summary>
    /// Writes the HTML body of an e-mail. The text is plain text and is HTML encoded as it is written, so names from
    /// the register cannot add markup. The encoder allows all of the Basic Multilingual Plane, so letters such as æ, ø
    /// and å are kept as they are.
    /// </summary>
    private sealed class EmailBody
    {
        private static readonly HtmlEncoder Encoder = HtmlEncoder.Create(UnicodeRanges.All);

        private readonly StringWriter _writer = new(CultureInfo.InvariantCulture);

        /// <summary>
        /// Writes a paragraph, with a line break between the lines.
        /// </summary>
        public EmailBody Paragraph(params string[] lines)
        {
            StartElement();
            _writer.Write("<p>");
            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    _writer.Write("<br>");
                }

                Encoder.Encode(_writer, lines[i]);
            }

            _writer.Write("</p>");
            return this;
        }

        /// <summary>
        /// Writes a bullet list.
        /// </summary>
        public EmailBody List(params string[] items)
        {
            StartElement();
            _writer.Write("<ul>");
            foreach (var item in items)
            {
                _writer.Write("<li>");
                Encoder.Encode(_writer, item);
                _writer.Write("</li>");
            }

            _writer.Write("</ul>");
            return this;
        }

        /// <summary>
        /// Writes the greeting from Altinn and the note that replies are not read.
        /// </summary>
        public EmailBody Closing(NotificationLanguage language)
        {
            var (greeting, note) = language switch
            {
                NotificationLanguage.Nynorsk => ("Med venleg helsing,", "Denne meldinga er automatisk generert. Svar til denne adressa blir ikkje behandla."),
                NotificationLanguage.English => ("Kind regards,", "This message was generated automatically. Replies to this address will not be processed."),
                _ => ("Med vennlig hilsen,", "Denne meldingen er automatisk generert. Svar til denne adressen vil ikke bli behandlet."),
            };

            Paragraph(greeting, "Altinn");
            StartElement();
            _writer.Write("<em>");
            Encoder.Encode(_writer, note);
            _writer.Write("</em>");
            return this;
        }

        /// <inheritdoc />
        public override string ToString() => _writer.ToString();

        private void StartElement()
        {
            if (_writer.GetStringBuilder().Length > 0)
            {
                _writer.Write('\n');
            }
        }
    }
}
