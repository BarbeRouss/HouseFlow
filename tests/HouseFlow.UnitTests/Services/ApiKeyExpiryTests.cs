using FluentAssertions;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HouseFlow.UnitTests.Services;

/// <summary>Optional expiry of API keys (#540), driven with a controllable clock.</summary>
public class ApiKeyExpiryTests
{
    private static readonly DateTime Start = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    private sealed class FakeClock(DateTime utcNow) : TimeProvider
    {
        private DateTimeOffset _now = new(utcNow, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
        public void SetNow(DateTime utc) => _now = new DateTimeOffset(utc, TimeSpan.Zero);
    }

    private readonly FakeClock _clock = new(Start);
    private readonly HouseFlowDbContext _context = new(new DbContextOptionsBuilder<HouseFlowDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly Guid _userId = Guid.NewGuid();

    public ApiKeyExpiryTests()
    {
        // ValidateKeyAsync includes the owner (required navigation: an inner join, even in memory).
        _context.Users.Add(new User
        {
            Id = _userId, Email = "owner@example.com", PasswordHash = "hash", FirstName = "Key", LastName = "Owner", CreatedAt = Start
        });
        _context.SaveChanges();
    }

    private ApiKeyService Service() => new(_context, NullLogger<ApiKeyService>.Instance, _clock);

    private static CreateApiKeyRequestDto Request(int? days, string name = "key") => new(name, "ReadWrite", days);

    [Theory]
    [InlineData(30)]
    [InlineData(90)]
    [InlineData(365)]
    public async Task CreateAsync_WithAllowedDuration_SetsExpiresAtFromTheServerClock(int days)
    {
        var created = await Service().CreateAsync(_userId, Request(days));

        created.ExpiresAt.Should().Be(Start.AddDays(days));
        (await _context.ApiKeys.SingleAsync()).ExpiresAt.Should().Be(Start.AddDays(days));
    }

    [Fact]
    public async Task CreateAsync_WithoutDuration_CreatesAKeyThatNeverExpires()
    {
        var created = await Service().CreateAsync(_userId, new CreateApiKeyRequestDto("legacy call"));

        created.ExpiresAt.Should().BeNull();
        (await _context.ApiKeys.SingleAsync()).ExpiresAt.Should().BeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(45)]
    [InlineData(366)]
    [InlineData(-30)]
    public async Task CreateAsync_WithAnyOtherDuration_IsRefused(int days)
    {
        var act = () => Service().CreateAsync(_userId, Request(days));

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*expiresInDays*");
        (await _context.ApiKeys.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task ValidateKeyAsync_RefusesAKeyOnceExpiresAtIsReached_ExactlyAtExpiresAtIncluded()
    {
        var service = Service();
        var created = await service.CreateAsync(_userId, Request(30));

        _clock.SetNow(Start.AddDays(30).AddTicks(-1));
        (await service.ValidateKeyAsync(created.Key)).Should().NotBeNull("one tick before the expiry the key still works");

        _clock.SetNow(Start.AddDays(30));
        (await service.ValidateKeyAsync(created.Key)).Should().BeNull("at ExpiresAt exactly the key is expired");

        _clock.SetNow(Start.AddDays(31));
        (await service.ValidateKeyAsync(created.Key)).Should().BeNull();
    }

    [Fact]
    public async Task ValidateKeyAsync_OnAnExpiredKey_DoesNotTouchLastUsedAt()
    {
        var service = Service();
        var created = await service.CreateAsync(_userId, Request(30));
        _clock.SetNow(Start.AddDays(10));
        await service.ValidateKeyAsync(created.Key);
        var lastUsed = (await _context.ApiKeys.SingleAsync()).LastUsedAt;
        lastUsed.Should().Be(Start.AddDays(10));

        _clock.SetNow(Start.AddDays(40));
        await service.ValidateKeyAsync(created.Key);

        (await _context.ApiKeys.AsNoTracking().SingleAsync()).LastUsedAt.Should().Be(lastUsed);
    }

    [Fact]
    public async Task ValidateKeyAsync_AcceptsAKeyWithoutExpiration_AtAnyTime()
    {
        var service = Service();
        var created = await service.CreateAsync(_userId, Request(null));

        _clock.SetNow(Start.AddYears(20));

        (await service.ValidateKeyAsync(created.Key)).Should().NotBeNull();
    }

    [Fact]
    public async Task ValidateKeyAsync_AcceptsAKeyCreatedBeforeTheColumnExisted()
    {
        var service = Service();
        var created = await service.CreateAsync(_userId, Request(null));
        var stored = await _context.ApiKeys.SingleAsync();
        stored.ExpiresAt = null; // what the migration leaves on existing rows
        await _context.SaveChangesAsync();

        (await service.ValidateKeyAsync(created.Key)).Should().NotBeNull();
    }

    [Fact]
    public async Task CreateAsync_ExpiredKeysDoNotCountInTheLimitOfFive()
    {
        var service = Service();
        for (var i = 0; i < 3; i++) await service.CreateAsync(_userId, Request(null, $"never-{i}"));
        for (var i = 0; i < 2; i++) await service.CreateAsync(_userId, Request(30, $"short-{i}"));

        var full = () => service.CreateAsync(_userId, Request(null, "sixth"));
        await full.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Maximum of 5*");

        _clock.SetNow(Start.AddDays(30)); // the two 30-day keys expire
        var created = await service.CreateAsync(_userId, Request(null, "sixth"));

        created.Name.Should().Be("sixth");
    }

    [Fact]
    public async Task CreateAsync_WithFiveUnexpiredKeys_IsStillRefused()
    {
        var service = Service();
        for (var i = 0; i < 5; i++) await service.CreateAsync(_userId, Request(365, $"year-{i}"));

        var act = () => service.CreateAsync(_userId, Request(90, "sixth"));

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Maximum of 5*");
    }

    [Fact]
    public async Task ListAsync_ReturnsExpiredKeysWithTheirExpiresAt_ButNotRevokedOnes()
    {
        var service = Service();
        var expiring = await service.CreateAsync(_userId, Request(30, "expiring"));
        var never = await service.CreateAsync(_userId, Request(null, "never"));
        var revoked = await service.CreateAsync(_userId, Request(90, "revoked"));
        await service.RevokeAsync(_userId, revoked.Id);

        _clock.SetNow(Start.AddDays(31));
        var listed = await service.ListAsync(_userId);

        listed.Select(k => k.Id).Should().BeEquivalentTo(new[] { expiring.Id, never.Id });
        listed.Single(k => k.Id == expiring.Id).ExpiresAt.Should().Be(Start.AddDays(30));
        listed.Single(k => k.Id == never.Id).ExpiresAt.Should().BeNull();
    }

    [Fact]
    public async Task RevokeAsync_OnAnExpiredKey_Works()
    {
        var service = Service();
        var created = await service.CreateAsync(_userId, Request(30));
        _clock.SetNow(Start.AddDays(31));

        await service.RevokeAsync(_userId, created.Id);

        (await service.ListAsync(_userId)).Should().BeEmpty();
    }

    [Fact]
    public void IsUsableAt_IsStrictlyBeforeExpiresAt_AndFalseOnceRevoked()
    {
        var key = new ApiKey { UserId = _userId, Name = "k", Prefix = "hf_12345678", KeyHash = "h", ExpiresAt = Start };

        key.IsUsableAt(Start.AddTicks(-1)).Should().BeTrue();
        key.IsUsableAt(Start).Should().BeFalse();
        key.ExpiresAt = null;
        key.IsUsableAt(Start.AddYears(50)).Should().BeTrue();
        key.RevokedAt = Start;
        key.IsUsableAt(Start.AddDays(-1)).Should().BeFalse();
    }
}
