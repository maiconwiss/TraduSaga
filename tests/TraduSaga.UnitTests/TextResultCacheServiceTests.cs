using TraduSaga.Processing.TextProcessing;

namespace TraduSaga.UnitTests;

public class TextResultCacheServiceTests
{
    [Fact]
    public void IsCached_UsesCaseInsensitiveDialogueKey()
    {
        var cache = new TextResultCacheService();

        Assert.False(cache.IsCached("Dialogue text", isSequentialText: false));
        cache.EndIteration();

        Assert.True(cache.IsCached("dialogue TEXT", isSequentialText: false));
    }

    [Fact]
    public void IsCached_ExpiresEntriesAtConfiguredLifetime()
    {
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));
        var cache = new TextResultCacheService(clock) { CacheLifeTimeMs = 3000 };
        cache.IsCached("Dialogue text", isSequentialText: false);
        cache.EndIteration();
        clock.Advance(TimeSpan.FromMilliseconds(3001));

        Assert.False(cache.IsCached("Dialogue text", isSequentialText: false));
    }

    [Fact]
    public void Reset_ClearsDialogueAndTranslationEntriesAndStartsNewIteration()
    {
        var cache = new TextResultCacheService();
        cache.IsCached("Dialogue text", isSequentialText: false);
        cache.EndIteration();
        Assert.True(cache.IsCached("Dialogue text", isSequentialText: false));

        cache.Reset();

        Assert.False(cache.IsCached("Dialogue text", isSequentialText: false));
    }

    [Fact]
    public void IsTranslatedCached_ScopesDuplicateCheckToIterationKey()
    {
        var cache = new TextResultCacheService();
        var firstIteration = Guid.NewGuid();
        var secondIteration = Guid.NewGuid();

        Assert.False(cache.IsTranslatedCached("Translated dialogue", firstIteration));
        Assert.True(cache.IsTranslatedCached("Translated dialogue", firstIteration));
        Assert.False(cache.IsTranslatedCached("Translated dialogue", secondIteration));
    }

    [Fact]
    public void IsCached_DoesNotSuppressDistinctDialogueForLowerSimilarityAlone()
    {
        var cache = new TextResultCacheService();
        cache.IsCached("The guard welcomes every traveler to the old city", score: 0.2f,
            isSequentialText: false, isAsianLanguage: false, out _);
        cache.EndIteration();

        var isSuppressed = cache.IsCached("The guard welcomes every traveler to the old harbor", score: 0.9f,
            isSequentialText: false, isAsianLanguage: false, out _);

        Assert.False(isSuppressed);
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;

        public ManualTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan amount) => _utcNow += amount;
    }
}
