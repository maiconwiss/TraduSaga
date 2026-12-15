using System.Collections.Generic;
using System.Drawing;
using System.Windows.Documents;
using TraduSaga.Configuration;
using TraduSaga.Infrastructure;
using TraduSaga.MVVM.Models;
using TraduSaga.MVVM.Views;
using TraduSaga.Processing;

namespace TraduSaga.UnitTests;

public class ChatWindowModelTranslationHistoryTests
{
    [Fact]
    public void AddTranslation_FollowsNewestAndNavigationStopsAtBothEnds()
    {
        var model = CreateModel();

        model.AddTranslation("First speech");
        model.AddTranslation("Second speech");

        Assert.Equal("Second speech", model.CurrentTranslationText);
        Assert.True(model.NavigateTranslationHistory(-1));
        Assert.Equal("First speech", model.CurrentTranslationText);
        Assert.False(model.NavigateTranslationHistory(-1));
        Assert.True(model.NavigateTranslationHistory(1));
        Assert.Equal("Second speech", model.CurrentTranslationText);
        Assert.False(model.NavigateTranslationHistory(1));
    }

    [Fact]
    public void AddTranslation_InsertsLateResultChronologicallyWithoutReplacingNewestSelection()
    {
        var model = CreateModel();

        model.AddTranslation("Current speech", 2);
        model.AddTranslation("Late earlier speech", 1);

        Assert.Equal("Current speech", model.CurrentTranslationText);
        Assert.True(model.NavigateTranslationHistory(-1));
        Assert.Equal("Late earlier speech", model.CurrentTranslationText);
    }

    [Fact]
    public void AddTranslation_PreservesSpeakerFormattingForEachHistoryEntry()
    {
        var model = CreateModel();
        model.AddTranslation($"Flame Mage{Environment.NewLine}First speech");
        model.AddTranslation($"Guard{Environment.NewLine}Second speech");

        Assert.Equal($"Guard{Environment.NewLine}Second speech", model.CurrentTranslationText);
        model.NavigateTranslationHistory(-1);
        Assert.Equal($"Flame Mage{Environment.NewLine}First speech", model.CurrentTranslationText);
    }

    [Fact]
    public void AddTranslation_PreservesAnOlderSelectionWhenNewSpeechArrives()
    {
        var model = CreateModel();
        model.AddTranslation("First speech");
        model.AddTranslation("Second speech");
        model.AddTranslation("Third speech");
        model.NavigateTranslationHistory(-1);

        model.AddTranslation("Fourth speech");

        Assert.Equal("Second speech", model.CurrentTranslationText);
        Assert.Equal(4, model.TranslationHistoryCount);
        model.NavigateTranslationHistory(1);
        Assert.Equal("Third speech", model.CurrentTranslationText);
        model.NavigateTranslationHistory(1);
        Assert.Equal("Fourth speech", model.CurrentTranslationText);
    }

    [Fact]
    public void AddTranslation_RetainsAtMost25AndMovesSelectionWhenSelectedSpeechIsEvicted()
    {
        var model = CreateModel();
        for (var speech = 1; speech <= 25; speech++)
        {
            model.AddTranslation($"Speech {speech}");
        }

        for (var step = 1; step < 25; step++)
        {
            model.NavigateTranslationHistory(-1);
        }

        Assert.Equal("Speech 1", model.CurrentTranslationText);
        model.AddTranslation("Speech 26");

        Assert.Equal(25, model.TranslationHistoryCount);
        Assert.Equal("Speech 2", model.CurrentTranslationText);
    }

    [Fact]
    public void AddTranslation_DoesNotChangeSelectionWhenAnUnselectedOldSpeechIsEvicted()
    {
        var model = CreateModel();
        for (var speech = 1; speech <= 25; speech++)
        {
            model.AddTranslation($"Speech {speech}");
        }

        model.NavigateTranslationHistory(-1);
        model.AddTranslation("Speech 26");

        Assert.Equal(25, model.TranslationHistoryCount);
        Assert.Equal("Speech 24", model.CurrentTranslationText);
    }

    [Fact]
    public void StartAndEndTranslation_ClearDisplayedSpeechHistory()
    {
        var processing = new TestProcessingService();
        var model = CreateModel(processing);
        model.AddTranslation("Old session speech");

        model.StartTranslation();
        Assert.Null(model.CurrentTranslationText);

        model.AddTranslation("Current session speech");
        model.EndTranslation();

        Assert.Null(model.CurrentTranslationText);
        Assert.Equal(0, model.TranslationHistoryCount);
        Assert.Equal(1, processing.StopCount);
    }

    [Theory]
    [InlineData(TextTypes.Info)]
    [InlineData(TextTypes.Error)]
    public void NonTranslationChatItemsRemainSeparateFromTranslationHistory(TextTypes type)
    {
        var model = CreateModel();
        model.AddTranslation("Current speech");
        ChatItemAddedEventArgs? addedItem = null;
        model.ChatItemAdded += (_, e) => addedItem = e;

        model.AddChatItem("A status message", type);
        model.ClearTranslationHistory();

        Assert.Null(model.CurrentTranslationText);
        Assert.Equal(0, model.TranslationHistoryCount);
        Assert.NotNull(addedItem);
        Assert.Equal("A status message", addedItem.Text);
        Assert.Equal(type, addedItem.TextType);
    }

    [Fact]
    public void TranslationBlockReplacementShowsSpeechFirstAndPreservesStatusBlocks()
    {
        var document = new FlowDocument();
        var statusBlock = new Paragraph(new Run("Translation started"));
        var firstSpeechBlock = new Paragraph(new Run("Flame Mage\nFirst speech"));
        document.Blocks.Add(statusBlock);

        var currentSpeech = ChatWindowView.ReplaceTranslationBlock(document.Blocks, null, firstSpeechBlock);
        var nextSpeechBlock = new Paragraph(new Run("Guard\nSecond speech"));
        currentSpeech = ChatWindowView.ReplaceTranslationBlock(document.Blocks, currentSpeech, nextSpeechBlock);

        Assert.Equal(2, document.Blocks.Count);
        Assert.Same(nextSpeechBlock, document.Blocks.FirstBlock);
        Assert.Same(statusBlock, document.Blocks.LastBlock);

        ChatWindowView.ReplaceTranslationBlock(document.Blocks, currentSpeech, null);

        Assert.Single(document.Blocks);
        Assert.Same(statusBlock, document.Blocks.FirstBlock);
    }

    [Fact]
    public void RemovingInformationalBlocksKeepsTranslationAndErrorsVisible()
    {
        var document = new FlowDocument();
        var speechBlock = new Paragraph(new Run("Short translated speech"));
        var informationalBlock = new Paragraph(new Run("Translation started"));
        var errorBlock = new Paragraph(new Run("Capture failed"));
        document.Blocks.Add(speechBlock);
        document.Blocks.Add(informationalBlock);
        document.Blocks.Add(errorBlock);
        var informationalBlocks = new List<Block> { informationalBlock };

        ChatWindowView.RemoveInformationalBlocks(document.Blocks, informationalBlocks);

        Assert.Equal(2, document.Blocks.Count);
        Assert.Same(speechBlock, document.Blocks.FirstBlock);
        Assert.Same(errorBlock, document.Blocks.LastBlock);
        Assert.Empty(informationalBlocks);
    }

    [Fact]
    public void AddingTranslationClearsInformationalItemsAndKeepsTrimmingCountConsistent()
    {
        var model = CreateModel();
        model.AddChatItem("Translation started", TextTypes.Info);
        model.AddChatItem("Capture failed", TextTypes.Error);
        var informationalItemsRemoved = false;
        model.InformationalChatItemsRemoved += (_, _) => informationalItemsRemoved = true;
        model.AddTranslation("First translated speech");
        var firstRemovalCount = 0;
        model.ChatFirstItemsRemoved += (_, e) => firstRemovalCount += e.NumberRemoved;

        for (var item = 0; item < 49; item++)
        {
            model.AddChatItem($"Status {item}", TextTypes.Info);
        }

        Assert.Equal(0, firstRemovalCount);
        Assert.True(informationalItemsRemoved);
        model.AddChatItem("Status 49", TextTypes.Info);

        Assert.Equal(21, firstRemovalCount);
    }

    [Fact]
    public void MouseWheelOutsideWindowDoesNotNavigateOrRunProcessing()
    {
        var processing = new TestProcessingService();
        var model = CreateModel(processing);
        model.AddTranslation("First speech");
        model.AddTranslation("Second speech");

        var handled = ChatWindowView.TryNavigateTranslationHistory(model, pointerOverWindow: false, wheelDelta: 120);

        Assert.False(handled);
        Assert.Equal("Second speech", model.CurrentTranslationText);
        Assert.Equal(0, processing.ProcessOnceCount);
    }

    [Fact]
    public void MouseWheelOverWindowNavigatesRetainedSpeechWithoutRunningProcessing()
    {
        var processing = new TestProcessingService();
        var model = CreateModel(processing);
        model.AddTranslation("First speech");
        model.AddTranslation("Second speech");

        var handled = ChatWindowView.TryNavigateTranslationHistory(model, pointerOverWindow: true, wheelDelta: 120);

        Assert.True(handled);
        Assert.Equal("First speech", model.CurrentTranslationText);
        Assert.Equal(0, processing.ProcessOnceCount);
    }

    private static ChatWindowModel CreateModel(TestProcessingService? processing = null) => new(
        new ChatWindowConfiguration(), new ScreenCaptureConfiguration(), new TranslationWindowGeometry(),
        processing ?? new TestProcessingService());

    private sealed class TestProcessingService : IProcessingService
    {
        public bool IsStarted { get; private set; }
        public int StopCount { get; private set; }
        public int ProcessOnceCount { get; private set; }

        public void StartProcessing() => IsStarted = true;

        public void ProcessOnce(RectangleF captureArea) => ProcessOnceCount++;

        public void StopProcessing()
        {
            StopCount++;
            IsStarted = false;
        }
    }
}
