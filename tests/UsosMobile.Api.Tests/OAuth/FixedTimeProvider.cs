namespace UsosMobile.Api.Tests.OAuth;

/// <summary>Zegar zatrzymany w podanej chwili – stały <c>oauth_timestamp</c> w testach.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public static FixedTimeProvider FromUnixSeconds(long seconds) =>
        new(DateTimeOffset.FromUnixTimeSeconds(seconds));

    public override DateTimeOffset GetUtcNow() => now;
}
