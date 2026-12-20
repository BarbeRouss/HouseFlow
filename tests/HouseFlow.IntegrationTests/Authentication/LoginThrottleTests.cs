using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Infrastructure.Auth;
using HouseFlow.Infrastructure.Data;
using HouseFlow.Infrastructure.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Authentication;

/// <summary>
/// Per-account throttling of failed logins (#539, audit F3). The HTTP tests go through the real API
/// (first block: 5 failures, then 429 <c>login_throttled</c>); the time-dependent rules (doubling, the
/// cap, the 24 h reset, concurrency, the purge) drive the <see cref="LoginThrottle"/> against the real
/// database with a clock the test moves — no sleep, no back-dating in SQL. PostgreSQL only: the upsert
/// is raw SQL.
/// </summary>
[Collection("Integration")]
public class LoginThrottleTests
{
    private const string Password = "Password123!";
    private const string JwtKey = "integration-test-jwt-key-for-the-login-throttle-0123456789";

    private readonly IntegrationTestFixture _fixture;

    public LoginThrottleTests(IntegrationTestFixture fixture) => _fixture = fixture;

    // ------------------------------------------------------------------ HTTP

    private async Task<string> RegisterAsync()
    {
        var email = $"throttle-{Guid.NewGuid():N}@example.com";
        var response = await _fixture.CreateApiClient().PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequestDto(firstName: "Test", lastName: "User", email: email, password: Password, consentAccepted: true));
        response.EnsureSuccessStatusCode();
        return email;
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequestDto(email: email, password: password, rememberMe: false));

    private static async Task FailAsync(HttpClient client, string email, int times)
    {
        for (var i = 1; i <= times; i++)
        {
            var response = await LoginAsync(client, email, "WrongPassword1!");
            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized, $"failure {i} is answered normally");
            (await response.ReadErrorCodeAsync()).Should().Be("invalid_credentials");
        }
    }

    private static async Task<int> RetryAfterOfBodyAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("retryAfter").GetInt32();
    }

    [Fact]
    public async Task Login_AfterFiveFailures_Returns429LoginThrottledWithRetryAfter()
    {
        var client = _fixture.CreateApiClient();
        var email = await RegisterAsync();

        await FailAsync(client, email, 5); // the 5th is still a 401: it is the one that locks

        var response = await LoginAsync(client, email, "WrongPassword1!");

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await response.ReadErrorCodeAsync()).Should().Be("login_throttled");
        var header = response.Headers.RetryAfter!.Delta!.Value.TotalSeconds;
        header.Should().BeInRange(1, 60);
        (await RetryAfterOfBodyAsync(response)).Should().BeInRange(1, 60);
    }

    [Fact]
    public async Task Login_DuringTheLockout_RefusesACorrectPassword_WithoutCheckingIt()
    {
        var client = _fixture.CreateApiClient();
        var email = await RegisterAsync();
        await FailAsync(client, email, 5);

        var response = await LoginAsync(client, email, Password);

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await response.ReadErrorCodeAsync()).Should().Be("login_throttled");
    }

    [Fact]
    public async Task Login_ForAnUnknownEmail_IsThrottledTheSameWay()
    {
        var client = _fixture.CreateApiClient();
        var known = await RegisterAsync();
        var unknown = $"nobody-{Guid.NewGuid():N}@example.com";
        await FailAsync(client, known, 5);
        await FailAsync(client, unknown, 5);

        var a = await LoginAsync(client, known, "WrongPassword1!");
        var b = await LoginAsync(client, unknown, "WrongPassword1!");

        b.StatusCode.Should().Be(a.StatusCode).And.Be(HttpStatusCode.TooManyRequests);
        (await b.ReadErrorCodeAsync()).Should().Be(await a.ReadErrorCodeAsync());
        Math.Abs((await RetryAfterOfBodyAsync(a)) - (await RetryAfterOfBodyAsync(b))).Should().BeLessThanOrEqualTo(2);
        Math.Abs(a.Headers.RetryAfter!.Delta!.Value.TotalSeconds - b.Headers.RetryAfter!.Delta!.Value.TotalSeconds)
            .Should().BeLessThanOrEqualTo(2);
    }

    [Fact]
    public async Task Login_EmailWrittenWithAnotherCaseAndSpaces_CountsAsTheSameAccount()
    {
        var client = _fixture.CreateApiClient();
        var email = await RegisterAsync();

        await FailAsync(client, email, 2);
        await FailAsync(client, email.ToUpperInvariant(), 2);
        await FailAsync(client, $"  {email}  ", 1);

        (await LoginAsync(client, email, Password)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Login_Success_ResetsTheFailureCount()
    {
        var client = _fixture.CreateApiClient();
        var email = await RegisterAsync();

        await FailAsync(client, email, 4);
        (await LoginAsync(client, email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Four more failures start from zero: still no lock-out.
        await FailAsync(client, email, 4);
        (await LoginAsync(client, email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_ARefusedAttempt_DoesNotCountAsAFailure()
    {
        var client = _fixture.CreateApiClient();
        var email = await RegisterAsync();
        await FailAsync(client, email, 5);

        var first = await RetryAfterOfBodyAsync(await LoginAsync(client, email, "WrongPassword1!"));
        for (var i = 0; i < 5; i++)
            (await LoginAsync(client, email, "WrongPassword1!")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        var last = await RetryAfterOfBodyAsync(await LoginAsync(client, email, "WrongPassword1!"));

        last.Should().BeLessThanOrEqualTo(first, "refused attempts neither count nor extend the delay");
    }

    // ------------------------------------------------------- Throttle, clock moved by the test

    private sealed class MovableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static string UniqueEmail() => $"clock-{Guid.NewGuid():N}@example.com";

    private static LoginThrottle NewThrottle(HouseFlowDbContext context, TimeProvider clock) =>
        new(context, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Key"] = JwtKey }).Build(), clock);

    private static async Task<(int Count, DateTime? LockedUntil, DateTime LastFailureAt)?> RowAsync(HouseFlowDbContext context, string email)
    {
        var key = LoginThrottle.Fingerprint(JwtKey, email);
        var row = await context.LoginThrottles.AsNoTracking().FirstOrDefaultAsync(t => t.KeyHash == key);
        return row is null ? null : (row.FailureCount, row.LockedUntil, row.LastFailureAt);
    }

    [Fact]
    public async Task RecordFailure_DoublesTheDelayFromTheFifthFailure_AndCapsItAt15Minutes()
    {
        await using var context = await _fixture.CreateDbContextAsync();
        var clock = new MovableClock(DateTimeOffset.UtcNow);
        var throttle = NewThrottle(context, clock);
        var email = UniqueEmail();

        var expectedMinutes = new[] { 0, 0, 0, 0, 1, 2, 4, 8, 15, 15, 15 };
        for (var failure = 1; failure <= expectedMinutes.Length; failure++)
        {
            await throttle.RecordFailureAsync(email);

            var row = (await RowAsync(context, email))!.Value;
            row.Count.Should().Be(failure);
            var remaining = await throttle.GetRetryAfterAsync(email);
            if (expectedMinutes[failure - 1] == 0)
                remaining.Should().BeNull($"failure {failure} is below the threshold");
            else
                remaining.Should().BeCloseTo(TimeSpan.FromMinutes(expectedMinutes[failure - 1]), TimeSpan.FromMilliseconds(1), $"failure {failure}");
            LoginThrottlePolicy.DelayFor(failure).Should().Be(TimeSpan.FromMinutes(expectedMinutes[failure - 1]),
                "the SQL and the policy constant describe the same rule");

            // The lock-out is over (and only then does a new failure count).
            clock.Now = clock.Now.AddMinutes(expectedMinutes[failure - 1] + 1);
        }
    }

    [Fact]
    public async Task RecordFailure_DuringTheLockout_NeitherCountsNorExtendsIt()
    {
        await using var context = await _fixture.CreateDbContextAsync();
        var clock = new MovableClock(DateTimeOffset.UtcNow);
        var throttle = NewThrottle(context, clock);
        var email = UniqueEmail();
        for (var i = 0; i < 5; i++) await throttle.RecordFailureAsync(email);
        var before = (await RowAsync(context, email))!.Value;

        clock.Now = clock.Now.AddSeconds(30);
        await throttle.RecordFailureAsync(email);

        (await RowAsync(context, email))!.Value.Should().Be(before);
        (await throttle.GetRetryAfterAsync(email)).Should().BeCloseTo(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task RecordFailure_After24HoursWithoutFailure_StartsFromZeroAgain()
    {
        await using var context = await _fixture.CreateDbContextAsync();
        var clock = new MovableClock(DateTimeOffset.UtcNow);
        var throttle = NewThrottle(context, clock);
        var email = UniqueEmail();
        for (var i = 0; i < 6; i++)
        {
            await throttle.RecordFailureAsync(email);
            clock.Now = clock.Now.AddMinutes(20);
        }
        (await RowAsync(context, email))!.Value.Count.Should().Be(6);

        clock.Now = clock.Now.AddHours(24);
        await throttle.RecordFailureAsync(email);

        var row = (await RowAsync(context, email))!.Value;
        row.Count.Should().Be(1);
        row.LockedUntil.Should().BeNull();
        (await throttle.GetRetryAfterAsync(email)).Should().BeNull();
    }

    [Fact]
    public async Task Reset_ForgetsTheFailures_AndLiftsTheLockout()
    {
        await using var context = await _fixture.CreateDbContextAsync();
        var throttle = NewThrottle(context, new MovableClock(DateTimeOffset.UtcNow));
        var email = UniqueEmail();
        for (var i = 0; i < 5; i++) await throttle.RecordFailureAsync(email);
        (await throttle.GetRetryAfterAsync(email)).Should().NotBeNull();

        await throttle.ResetAsync(email);

        (await throttle.GetRetryAfterAsync(email)).Should().BeNull();
        (await RowAsync(context, email)).Should().BeNull();
    }

    [Fact]
    public async Task RecordFailure_FromManyConcurrentRequests_KeepsAConsistentState()
    {
        var email = UniqueEmail();
        var clock = new MovableClock(DateTimeOffset.UtcNow);
        const int attempts = 12;

        await Task.WhenAll(Enumerable.Range(0, attempts).Select(async _ =>
        {
            await using var context = await _fixture.CreateDbContextAsync();
            await NewThrottle(context, clock).RecordFailureAsync(email);
        }));

        await using var verify = await _fixture.CreateDbContextAsync();
        var row = (await RowAsync(verify, email))!.Value;
        // Once the 5th failure has locked the address, the others are ignored: no lost update, no
        // count beyond the threshold, and the delay is the one of the threshold.
        row.Count.Should().BeInRange(LoginThrottlePolicy.Threshold, attempts);
        row.LockedUntil.Should().NotBeNull();
        (row.LockedUntil!.Value - row.LastFailureAt).Should().Be(LoginThrottlePolicy.DelayFor(row.Count));
    }

    [Fact]
    public async Task TheRow_HoldsOnlyAFingerprint_NeverTheEmail()
    {
        await using var context = await _fixture.CreateDbContextAsync();
        var email = UniqueEmail();
        await NewThrottle(context, TimeProvider.System).RecordFailureAsync(email);

        var key = LoginThrottle.Fingerprint(JwtKey, email);
        key.Should().HaveCount(32);
        System.Text.Encoding.UTF8.GetString(key).Should().NotContain(email);
        LoginThrottle.Fingerprint(JwtKey + "x", email).Should().NotEqual(key, "the fingerprint depends on the server key");
    }

    // ------------------------------------------------------------------------------ Purge

    [Fact]
    public async Task DataRetentionJob_DeletesCountersWithoutFailureSince24Hours_AndKeepsTheRecentOnes()
    {
        await using var context = await _fixture.CreateDbContextAsync();
        var stale = UniqueEmail();
        var recent = UniqueEmail();
        var throttle = NewThrottle(context, new MovableClock(DateTimeOffset.UtcNow.AddHours(-25)));
        await throttle.RecordFailureAsync(stale);
        var now = NewThrottle(context, TimeProvider.System);
        await now.RecordFailureAsync(recent);

        var job = new DataRetentionJob(context, Options.Create(new DataRetentionOptions()),
            NullLogger<DataRetentionJob>.Instance, TimeProvider.System);
        await job.ExecuteAsync();

        (await RowAsync(context, stale)).Should().BeNull();
        (await RowAsync(context, recent)).Should().NotBeNull();
    }
}
