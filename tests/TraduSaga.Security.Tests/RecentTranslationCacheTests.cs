using TraduSaga.Processing.TextProcessing;

namespace TraduSaga.Security.Tests;

public class RecentTranslationCacheTests
{
    [Fact]
    public void TryGetDisplayText_ReusesTranslationWithNewSpeakerOnSeparateLine()
    {
        var cache = new RecentTranslationCache();
        cache.Store("How can I help you?", "Como posso ajudar?");

        var found = cache.TryGetDisplayText("How can I help you?", "Flame Mage", out var displayText);

        Assert.True(found);
        Assert.Equal($"Flame Mage{Environment.NewLine}Como posso ajudar?", displayText);
    }

    [Fact]
    public void TryGetDisplayText_UsesOnlyTranslationWhenSpeakerIsMissing()
    {
        var cache = new RecentTranslationCache();
        cache.Store("How can I help you?", "Como posso ajudar?");

        var found = cache.TryGetDisplayText("How can I help you?", null, out var displayText);

        Assert.True(found);
        Assert.Equal("Como posso ajudar?", displayText);
    }

    [Fact]
    public void TryGetDisplayText_ReturnsMissForUntranslatedDialogue()
    {
        var cache = new RecentTranslationCache();

        Assert.False(cache.TryGetDisplayText("Unknown dialogue", "Mage", out _));
    }

    [Fact]
    public void Clear_RemovesEntriesAfterTranslationSettingsChange()
    {
        var cache = new RecentTranslationCache();
        cache.Store("Hello", "Olá");

        cache.Clear();

        Assert.False(cache.TryGetDisplayText("Hello", "Mage", out _));
    }

    [Fact]
    public void Store_EvictsOldestEntryWhenCapacityIsExceeded()
    {
        var cache = new RecentTranslationCache();
        for (var index = 0; index < 20; index++)
        {
            cache.Store($"Dialogue {index}", $"Translation {index}");
        }

        cache.Store("Dialogue 20", "Translation 20");

        Assert.False(cache.TryGetDisplayText("Dialogue 0", "Mage", out _));
        Assert.True(cache.TryGetDisplayText("Dialogue 20", "Mage", out var displayText));
        Assert.Equal($"Mage{Environment.NewLine}Translation 20", displayText);
    }
}
