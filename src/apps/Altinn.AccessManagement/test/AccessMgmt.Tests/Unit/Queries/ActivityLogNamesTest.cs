using Altinn.AccessMgmt.PersistenceEF.Queries;

namespace Altinn.AccessManagement.Tests.Unit.Queries;

/// <summary>
/// Pins how <see cref="ActivityLogNames"/> picks the shown name and matches a search term:
/// the shown name follows the language with bokmål as fallback, the term matches any language.
/// </summary>
[UnitTest]
public class ActivityLogNamesTest
{
    private static readonly ActivityLogNames Names = new("Rettighetshaver", "Rettshavar", "Rightholder");

    [Theory]
    [InlineData("eng", "Rightholder")]
    [InlineData("nno", "Rettshavar")]
    [InlineData("nob", "Rettighetshaver")]
    [InlineData(null, "Rettighetshaver")]
    [InlineData("xyz", "Rettighetshaver")]
    public void For_PicksLanguage_FallingBackToBokmal(string languageCode, string expected)
        => Assert.Equal(expected, Names.For(languageCode));

    [Fact]
    public void For_UntranslatedName_FallsBackToBokmal()
    {
        var untranslated = new ActivityLogNames("Bare bokmål", null, null);

        Assert.Equal("Bare bokmål", untranslated.For("eng"));
        Assert.Equal("Bare bokmål", untranslated.For("nno"));
    }

    [Theory]
    [InlineData("rettighets")]
    [InlineData("SHAVAR")]
    [InlineData("holder")]
    public void Matches_TermInAnyLanguage_ReturnsTrue(string term)
        => Assert.True(Names.Matches(term));

    [Fact]
    public void Matches_TermInNoLanguage_ReturnsFalse()
        => Assert.False(Names.Matches("revisor"));
}
