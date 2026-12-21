using FluentAssertions;
using HouseFlow.Web.Services;

namespace HouseFlow.UnitTests.Web;

/// <summary>
/// #517 (C6): number of skeleton rows of a list while it loads = the last known count in the session, 3 by default;
/// linked from src/HouseFlow.Web/Services/SkeletonCountCache.cs.
/// </summary>
public class SkeletonCountCacheTests
{
    private static readonly Guid A = new("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = new("00000000-0000-0000-0000-00000000000b");

    [Fact]
    public void Unknown_list_shows_the_default_three_rows()
        => new SkeletonCountCache().Get("house:1:devices").Should().Be(SkeletonCountCache.DefaultCount).And.Be(3);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(7, 7)]
    [InlineData(SkeletonCountCache.MaxCount, SkeletonCountCache.MaxCount)]
    [InlineData(100, SkeletonCountCache.MaxCount)]
    public void Known_list_shows_its_last_count(int loaded, int expected)
    {
        var cache = new SkeletonCountCache();
        cache.Set("dashboard:tasks", loaded);
        cache.Get("dashboard:tasks").Should().Be(expected);
    }

    [Fact]
    public void An_empty_list_still_gets_one_row_so_the_layout_does_not_jump_when_the_empty_block_arrives()
    {
        var cache = new SkeletonCountCache();
        cache.Set("house:1:devices", 0);
        cache.Get("house:1:devices").Should().Be(1);
    }

    [Fact]
    public void The_last_load_wins_and_lists_are_independent()
    {
        var cache = new SkeletonCountCache();
        cache.Set(SkeletonCountCache.Keys.HouseDevices(A), 5);
        cache.Set(SkeletonCountCache.Keys.HouseDevices(A), 2);
        cache.Set(SkeletonCountCache.Keys.HouseDevices(B), 4);

        cache.Get(SkeletonCountCache.Keys.HouseDevices(A)).Should().Be(2);
        cache.Get(SkeletonCountCache.Keys.HouseDevices(B)).Should().Be(4);
        cache.Get(SkeletonCountCache.Keys.DeviceTypes(A)).Should().Be(3);
    }

    [Fact]
    public void A_negative_count_is_treated_as_empty()
    {
        var cache = new SkeletonCountCache();
        cache.Set("x", -4);
        cache.Get("x").Should().Be(1);
    }
}
