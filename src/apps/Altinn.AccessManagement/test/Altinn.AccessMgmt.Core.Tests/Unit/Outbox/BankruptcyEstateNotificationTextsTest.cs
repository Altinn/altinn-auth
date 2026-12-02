using Altinn.AccessMgmt.Core.Notifications;

namespace Altinn.AccessMgmt.Core.Tests.Unit.Outbox;

/// <summary>
/// Pure unit tests for the e-mail texts in <see cref="BankruptcyEstateNotificationTexts"/>.
/// </summary>
[UnitTest]
public class BankruptcyEstateNotificationTextsTest
{
    [Theory]
    [InlineData("nb", NotificationLanguage.Bokmal)]
    [InlineData("nn", NotificationLanguage.Nynorsk)]
    [InlineData("en", NotificationLanguage.English)]
    [InlineData("NN", NotificationLanguage.Nynorsk)]
    [InlineData(" en ", NotificationLanguage.English)]
    [InlineData("se", NotificationLanguage.Bokmal)]
    [InlineData("", NotificationLanguage.Bokmal)]
    [InlineData(null, NotificationLanguage.Bokmal)]
    public void FromLanguageCode_MapsProfileLanguage_DefaultsToBokmal(string code, NotificationLanguage expected)
    {
        BankruptcyEstateNotificationTexts.FromLanguageCode(code).Should().Be(expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AdministratorAdded_LessThanTwoEstates_UsesSingular(int count)
    {
        var (_, nb) = BankruptcyEstateNotificationTexts.AdministratorAdded(NotificationLanguage.Bokmal, "Bodil Bostyrer", count);
        var (_, nn) = BankruptcyEstateNotificationTexts.AdministratorAdded(NotificationLanguage.Nynorsk, "Bodil Bostyrer", count);
        var (_, en) = BankruptcyEstateNotificationTexts.AdministratorAdded(NotificationLanguage.English, "Bodil Bostyrer", count);

        nb.Should().Contain("vil du se konkursboet du har fått.");
        nn.Should().Contain("vil du sjå konkursbuet du har fått.");
        en.Should().Contain("you will see the bankruptcy estate you have been given access to.");
        nb.Should().NotContain($" {count} ");
    }

    [Fact]
    public void AdministratorAdded_TwoOrMoreEstates_UsesPluralWithCount()
    {
        var (_, nb) = BankruptcyEstateNotificationTexts.AdministratorAdded(NotificationLanguage.Bokmal, "Bodil Bostyrer", 92);
        var (_, nn) = BankruptcyEstateNotificationTexts.AdministratorAdded(NotificationLanguage.Nynorsk, "Bodil Bostyrer", 92);
        var (_, en) = BankruptcyEstateNotificationTexts.AdministratorAdded(NotificationLanguage.English, "Bodil Bostyrer", 92);

        nb.Should().Contain("vil du se de 92 konkursboene du har fått.");
        nn.Should().Contain("vil du sjå dei 92 konkursbua du har fått.");
        en.Should().Contain("you will see the 92 bankruptcy estates you have been given access to.");
    }

    [Fact]
    public void AdministratorAdded_Bokmal_NamesBostyrerAndPackages()
    {
        var (subject, body) = BankruptcyEstateNotificationTexts.AdministratorAdded(NotificationLanguage.Bokmal, "Bodil Bostyrer", 2);

        subject.Should().Be("Du har fått fullmakt i Altinn");
        body.Should().StartWith("<p>Hei,</p>");
        body.Should().Contain("<p>Du har fått fullmakt som konkursboadministrator for bostyrer Bodil Bostyrer. Dette betyr at du har fått tilgangspakkene:</p>");
        body.Should().Contain("<ul><li>Konkursbo lesetilgang</li><li>Konkursbo skrivetilgang</li><li>Hovedadministrator</li></ul>");
        body.Should().Contain("<p>Du vil også finne Bodil Bostyrer i aktørlisten din.");
        body.Should().EndWith("<em>Denne meldingen er automatisk generert. Svar til denne adressen vil ikke bli behandlet.</em>");
    }

    [Theory]
    [InlineData(NotificationLanguage.Bokmal, "Som konkursboadministrator for Bodil Bostyrer har du fått tilgang til et nytt konkursbo:<br>399970001 - Konkursbo Én")]
    [InlineData(NotificationLanguage.Nynorsk, "Som konkursbuadministrator for Bodil Bostyrer har du fått tilgang til eit nytt konkursbu:<br>399970001 - Konkursbo Én")]
    [InlineData(NotificationLanguage.English, "As bankruptcy estate administrator for Bodil Bostyrer, you have been given access to a new bankruptcy estate:<br>399970001 - Konkursbo Én")]
    public void EstateAccessAdded_NamesBostyrerAndEstate(NotificationLanguage language, string expected)
    {
        var (_, body) = BankruptcyEstateNotificationTexts.EstateAccessAdded(language, "Bodil Bostyrer", "399970001", "Konkursbo Én");

        body.Should().Contain(expected);
    }

    [Theory]
    [InlineData(NotificationLanguage.Bokmal, "Du har blitt fratatt fullmakten:<br>Konkursboadministrator<br>på vegne av bostyrer Bodil Bostyrer.")]
    [InlineData(NotificationLanguage.Nynorsk, "Fullmakta di er trekt tilbake:<br>Konkursbuadministrator<br>på vegner av bustyrar Bodil Bostyrer.")]
    [InlineData(NotificationLanguage.English, "The following authorisation has been revoked:<br>Bankruptcy estate administrator<br>on behalf of the trustee Bodil Bostyrer.")]
    public void AdministratorRemoved_NamesBostyrer(NotificationLanguage language, string expected)
    {
        var (_, body) = BankruptcyEstateNotificationTexts.AdministratorRemoved(language, "Bodil Bostyrer");

        body.Should().Contain(expected);
    }

    [Theory]
    [InlineData(NotificationLanguage.Bokmal, "Bodil Bostyrer er ikke lenger bostyrer for:<br>399970001 - Konkursbo Én")]
    [InlineData(NotificationLanguage.Nynorsk, "Bodil Bostyrer er ikkje lenger bustyrar for:<br>399970001 - Konkursbo Én")]
    [InlineData(NotificationLanguage.English, "Bodil Bostyrer is no longer the trustee for:<br>399970001 - Konkursbo Én")]
    public void EstateAccessRemoved_NamesBostyrerAndEstate(NotificationLanguage language, string expected)
    {
        var (_, body) = BankruptcyEstateNotificationTexts.EstateAccessRemoved(language, "Bodil Bostyrer", "399970001", "Konkursbo Én");

        body.Should().Contain(expected);
    }

    [Theory]
    [InlineData(NotificationLanguage.Bokmal, "Du har fått fullmakt i Altinn", "Du har blitt fratatt fullmakt i Altinn")]
    [InlineData(NotificationLanguage.Nynorsk, "Du har fått fullmakt i Altinn", "Du har mista fullmakt i Altinn")]
    [InlineData(NotificationLanguage.English, "You have been given authorisation in Altinn", "Your authorisation in Altinn has been revoked")]
    public void Subjects_AreSharedByAddedAndByRemovedTexts(NotificationLanguage language, string added, string removed)
    {
        BankruptcyEstateNotificationTexts.AdministratorAdded(language, "B", 2).Subject.Should().Be(added);
        BankruptcyEstateNotificationTexts.EstateAccessAdded(language, "B", "1", "E").Subject.Should().Be(added);
        BankruptcyEstateNotificationTexts.AdministratorRemoved(language, "B").Subject.Should().Be(removed);
        BankruptcyEstateNotificationTexts.EstateAccessRemoved(language, "B", "1", "E").Subject.Should().Be(removed);
    }

    [Fact]
    public void Names_AreHtmlEncoded()
    {
        var (_, body) = BankruptcyEstateNotificationTexts.EstateAccessAdded(NotificationLanguage.Bokmal, "<b>Bodil</b>", "399970001", "Konkursbo & Co");

        body.Should().Contain("&lt;b&gt;Bodil&lt;/b&gt;");
        body.Should().Contain("Konkursbo &amp; Co");
        body.Should().NotContain("<b>Bodil</b>");
    }
}
