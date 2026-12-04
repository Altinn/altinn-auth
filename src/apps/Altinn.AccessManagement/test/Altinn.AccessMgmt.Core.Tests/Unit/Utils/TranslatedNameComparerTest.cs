using Altinn.AccessMgmt.Core.Utils;

namespace Altinn.AccessMgmt.Core.Tests.Unit.Utils;

[UnitTest]
public class TranslatedNameComparerTest
{
    [Theory]
    [InlineData("nob")]
    [InlineData("nno")]
    public void ForLanguage_Norwegian_SortsAeOeAaAfterZInNorwegianOrder(string languageCode)
    {
        var names = new[] { "Åpning", "Øvrig", "Zebra", "Ærlig", "Avgift" };

        var sorted = names.Order(TranslatedNameComparer.ForLanguage(languageCode)).ToArray();

        Assert.Equal(["Avgift", "Zebra", "Ærlig", "Øvrig", "Åpning"], sorted);
    }

    [Fact]
    public void ForLanguage_English_SortsAlphabetically()
    {
        var names = new[] { "Taxes", "agriculture", "Building", "Transport" };

        var sorted = names.Order(TranslatedNameComparer.ForLanguage("eng")).ToArray();

        Assert.Equal(["agriculture", "Building", "Taxes", "Transport"], sorted);
    }

    [Fact]
    public void ForLanguage_IgnoresCase()
    {
        var comparer = TranslatedNameComparer.ForLanguage("nob");

        Assert.Equal(0, comparer.Compare("æble", "ÆBLE"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("deu")]
    [InlineData("NOB")]
    public void ForLanguage_UnknownEmptyOrUppercase_UsesBokmal(string languageCode)
    {
        Assert.Same(TranslatedNameComparer.ForLanguage("nob"), TranslatedNameComparer.ForLanguage(languageCode));
    }

    [Theory]
    [InlineData("NNO", "nno")]
    [InlineData(" eng ", "eng")]
    public void ForLanguage_NormalisesCaseAndWhitespace(string languageCode, string expected)
    {
        Assert.Same(TranslatedNameComparer.ForLanguage(expected), TranslatedNameComparer.ForLanguage(languageCode));
    }
}
