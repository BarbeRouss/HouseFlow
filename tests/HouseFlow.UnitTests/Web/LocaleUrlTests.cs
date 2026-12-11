using FluentAssertions;
using HouseFlow.Web.Localization;

namespace HouseFlow.UnitTests.Web;

/// <summary>
/// #430: URL reached when a visitor switches language from P01/P02/P03 (and from P11), linked from
/// src/HouseFlow.Web/Localization/LocaleUrl.cs.
/// </summary>
public class LocaleUrlTests
{
    [Theory]
    [InlineData("https://houseflow.test/fr", "en", "/en")]
    [InlineData("https://houseflow.test/en", "fr", "/fr")]
    [InlineData("https://houseflow.test/", "en", "/en")]
    [InlineData("https://houseflow.test", "en", "/en")]
    [InlineData("https://houseflow.test/fr/login", "en", "/en/login")]
    [InlineData("https://houseflow.test/en/register", "fr", "/fr/register")]
    [InlineData("https://houseflow.test/fr/login?returnUrl=%2Ffr%2Fhouses", "en", "/en/login?returnUrl=%2Ffr%2Fhouses")]
    [InlineData("https://houseflow.test/fr/register?invitation=abc", "en", "/en/register?invitation=abc")]
    [InlineData("https://houseflow.test/en/settings#preferences", "fr", "/fr/settings#preferences")]
    [InlineData("http://localhost:3000/fr/houses/1/devices", "en", "/en/houses/1/devices")]
    public void Switch_replaces_or_adds_the_locale_prefix_and_keeps_query_and_fragment(string uri, string newLocale, string expected)
        => LocaleUrl.Switch(uri, newLocale).Should().Be(expected);

    [Fact]
    public void Switch_does_not_take_a_longer_first_segment_for_a_prefix()
        => LocaleUrl.Switch("https://houseflow.test/french", "en").Should().Be("/en/french");
}
