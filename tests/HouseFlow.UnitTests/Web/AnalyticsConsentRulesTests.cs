using FluentAssertions;
using HouseFlow.Web.Rules;

namespace HouseFlow.UnitTests.Web;

/// <summary>Analytics consent (#439): what the stored choice means, and which PostHog key is acceptable.</summary>
public class AnalyticsConsentRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(AnalyticsChoice.Accepted)]
    [InlineData(AnalyticsChoice.Refused)]
    public void A_stored_choice_is_read_back(AnalyticsChoice choice)
    {
        var stored = AnalyticsConsentRules.Serialize(choice, Now);

        AnalyticsConsentRules.Read(stored, Now.AddDays(1)).Should().Be(choice);
    }

    [Fact]
    public void A_stored_choice_holds_only_the_answer_and_its_date()
    {
        AnalyticsConsentRules.Serialize(AnalyticsChoice.Accepted, Now)
            .Should().Be("""{"choice":"accepted","at":"2026-12-11T12:00:00.0000000Z"}""");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("\"accepted\"")]
    [InlineData("{}")]
    [InlineData("""{"choice":"accepted"}""")]
    [InlineData("""{"at":"2026-12-01T00:00:00Z"}""")]
    [InlineData("""{"choice":"maybe","at":"2026-12-01T00:00:00Z"}""")]
    [InlineData("""{"choice":1,"at":"2026-12-01T00:00:00Z"}""")]
    [InlineData("""{"choice":"accepted","at":"yesterday"}""")]
    [InlineData("""{"choice":"accepted","at":12}""")]
    public void Missing_or_corrupted_values_mean_no_choice(string? stored)
    {
        AnalyticsConsentRules.Read(stored, Now).Should().Be(AnalyticsChoice.None);
    }

    [Fact]
    public void The_choice_is_valid_until_183_days_then_asked_again()
    {
        var accepted = AnalyticsConsentRules.Serialize(AnalyticsChoice.Accepted, Now);
        var refused = AnalyticsConsentRules.Serialize(AnalyticsChoice.Refused, Now);

        AnalyticsConsentRules.Read(accepted, Now.AddDays(182).AddHours(23)).Should().Be(AnalyticsChoice.Accepted);
        AnalyticsConsentRules.Read(accepted, Now.AddDays(183)).Should().Be(AnalyticsChoice.None);
        AnalyticsConsentRules.Read(refused, Now.AddDays(182).AddHours(23)).Should().Be(AnalyticsChoice.Refused);
        AnalyticsConsentRules.Read(refused, Now.AddDays(183)).Should().Be(AnalyticsChoice.None);
    }

    [Fact]
    public void A_choice_dated_in_the_future_is_not_trusted()
    {
        var stored = AnalyticsConsentRules.Serialize(AnalyticsChoice.Accepted, Now.AddDays(30));

        AnalyticsConsentRules.Read(stored, Now).Should().Be(AnalyticsChoice.None);
    }

    [Theory]
    [InlineData("phc_AbC123xyz", true)]
    [InlineData("phc_a", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData(" ", false)]
    [InlineData("null", false)]
    [InlineData("phc_", false)]
    [InlineData("phx_AbC123", false)]
    [InlineData("phc_ab cd", false)]
    [InlineData("phc_ab'cd", false)]
    [InlineData("phc_ab\"cd", false)]
    [InlineData("phc_ab\ncd", false)]
    [InlineData("phc_AbC123\n", false)]
    public void Only_a_public_project_key_is_accepted(string? key, bool valid)
    {
        AnalyticsConsentRules.IsValidKey(key).Should().Be(valid);
    }
}
