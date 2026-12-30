using TraduSaga.Configuration;
using TraduSaga.MVVM.Models;
using TraduSaga.Processing;

namespace TraduSaga.UnitTests;

public sealed class DialogueAutoHideTests
{
    [Fact]
    public void AbsenceRequiresTwoContinuousSecondsAndConfirmsOnlyOnce()
    {
        var tracker = new DialogueAbsenceTracker();

        Assert.False(tracker.ObserveNoDialogue(TimeSpan.Zero));
        Assert.False(tracker.ObserveNoDialogue(TimeSpan.FromMilliseconds(1999)));
        Assert.True(tracker.ObserveNoDialogue(TimeSpan.FromMilliseconds(2000)));
        Assert.False(tracker.ObserveNoDialogue(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void DialogueObservationResetsTheAbsenceDelay()
    {
        var tracker = new DialogueAbsenceTracker();

        Assert.False(tracker.ObserveNoDialogue(TimeSpan.Zero));
        Assert.True(tracker.ObserveDialogue());
        Assert.False(tracker.ObserveNoDialogue(TimeSpan.FromSeconds(3)));
        Assert.False(tracker.ObserveNoDialogue(TimeSpan.FromMilliseconds(4999)));
        Assert.True(tracker.ObserveNoDialogue(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void DetectionFailureResetsTheAbsenceDelayWithoutConfirmingIt()
    {
        var tracker = new DialogueAbsenceTracker();

        Assert.False(tracker.ObserveNoDialogue(TimeSpan.Zero));
        Assert.True(tracker.ObserveUnknown());
        Assert.False(tracker.ObserveNoDialogue(TimeSpan.FromSeconds(3)));
        Assert.True(tracker.ObserveNoDialogue(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void AutomaticHidingIsEnabledByDefault()
    {
        Assert.True(ChatWindowConfiguration.Default.AutoHideWhenNoDialogueEnabled);
    }

    [Fact]
    public void ConfirmedAbsenceHidesOnlyWhenAutomaticHidingIsEnabled()
    {
        var enabled = new DialogueOverlayVisibilityController();
        var disabled = new DialogueOverlayVisibilityController();

        enabled.ObserveNoDialogue(autoHideEnabled: true, latestTranslationOrder: 0);
        disabled.ObserveNoDialogue(autoHideEnabled: false, latestTranslationOrder: 0);

        Assert.False(enabled.IsVisible);
        Assert.True(disabled.IsVisible);
    }

    [Fact]
    public void ManualVisibilityChoiceHoldsUntilNextDialogueAndTranslation()
    {
        var controller = new DialogueOverlayVisibilityController();
        controller.ObserveNoDialogue(autoHideEnabled: true, latestTranslationOrder: 4);

        controller.ToggleManually(autoHideEnabled: true);
        controller.ObserveNoDialogue(autoHideEnabled: true, latestTranslationOrder: 4);
        Assert.True(controller.IsVisible);

        controller.ConfirmDialogue(translationOrder: 5);
        Assert.True(controller.IsVisible);

        controller.TranslationPublished(autoHideEnabled: true, translationOrder: 5);
        Assert.True(controller.IsVisible);
    }

    [Fact]
    public void ManualHideIsNotOverriddenByContinuedAbsenceAndResetsOnNewDialogue()
    {
        var controller = new DialogueOverlayVisibilityController();
        controller.ToggleManually(autoHideEnabled: true);
        Assert.False(controller.IsVisible);

        controller.ObserveNoDialogue(autoHideEnabled: true, latestTranslationOrder: 4);
        Assert.False(controller.IsVisible);

        controller.ConfirmDialogue(translationOrder: 5);
        controller.TranslationPublished(autoHideEnabled: true, translationOrder: 5);
        Assert.True(controller.IsVisible);
    }

    [Fact]
    public void StoppingTranslationHidesOnlyWhenAutomaticHidingIsEnabled()
    {
        var enabled = new DialogueOverlayVisibilityController();
        var disabled = new DialogueOverlayVisibilityController();

        enabled.HideForTranslationStop(autoHideEnabled: true);
        disabled.HideForTranslationStop(autoHideEnabled: false);

        Assert.False(enabled.IsVisible);
        Assert.True(disabled.IsVisible);
    }

    [Fact]
    public void LateTranslationFromBeforeAbsenceDoesNotReopenTheWindow()
    {
        var controller = new DialogueOverlayVisibilityController();
        controller.ObserveNoDialogue(autoHideEnabled: true, latestTranslationOrder: 7);

        controller.TranslationPublished(autoHideEnabled: true, translationOrder: 7);
        Assert.False(controller.IsVisible);

        controller.ConfirmDialogue(translationOrder: 8);
        controller.TranslationPublished(autoHideEnabled: true, translationOrder: 7);
        Assert.False(controller.IsVisible);

        controller.TranslationPublished(autoHideEnabled: true, translationOrder: 8);
        Assert.True(controller.IsVisible);
    }

    [Fact]
    public void TranslationFromUnconfirmedCandidateAfterAbsenceDoesNotReopenTheWindow()
    {
        var controller = new DialogueOverlayVisibilityController();
        controller.ObserveNoDialogue(autoHideEnabled: true, latestTranslationOrder: 7);
        controller.ObserveDialogue();

        controller.TranslationPublished(autoHideEnabled: true, translationOrder: 8);

        Assert.False(controller.IsVisible);

        controller.ConfirmDialogue(translationOrder: 9);
        controller.TranslationPublished(autoHideEnabled: true, translationOrder: 9);

        Assert.True(controller.IsVisible);
    }

    [Fact]
    public void DetectionFailurePreservesTheCurrentOverlayVisibility()
    {
        var visible = new DialogueOverlayVisibilityController();
        var hidden = new DialogueOverlayVisibilityController();
        hidden.ObserveNoDialogue(autoHideEnabled: true, latestTranslationOrder: 0);

        visible.ObserveUnknown();
        hidden.ObserveUnknown();

        Assert.True(visible.IsVisible);
        Assert.False(hidden.IsVisible);
    }

    [Fact]
    public void OneTimeTranslationReopensAnAutomaticallyHiddenWindow()
    {
        var controller = new DialogueOverlayVisibilityController();
        controller.ObserveNoDialogue(autoHideEnabled: true, latestTranslationOrder: 0);
        Assert.False(controller.IsVisible);

        controller.TranslationPublished(autoHideEnabled: true, translationOrder: null);

        Assert.True(controller.IsVisible);
    }

    [Fact]
    public void VisibilityShortcutDoesNotChangeProcessingWhenAutomaticHidingIsEnabled()
    {
        var controller = new DialogueOverlayVisibilityController();
        var starts = 0;
        var stops = 0;

        controller.ApplyVisibilityShortcut(true, () => starts++, () => stops++);
        controller.ApplyVisibilityShortcut(true, () => starts++, () => stops++);

        Assert.Equal(0, starts);
        Assert.Equal(0, stops);
        Assert.True(controller.IsVisible);
    }

    [Fact]
    public void VisibilityShortcutKeepsExistingProcessingBehaviorWhenAutomaticHidingIsDisabled()
    {
        var controller = new DialogueOverlayVisibilityController();
        var starts = 0;
        var stops = 0;

        controller.ApplyVisibilityShortcut(false, () => starts++, () => stops++);
        controller.ApplyVisibilityShortcut(false, () => starts++, () => stops++);

        Assert.Equal(1, starts);
        Assert.Equal(1, stops);
        Assert.True(controller.IsVisible);
    }

    [Fact]
    public void DisablingAutomaticHidingRestoresAnAutomaticallyHiddenWindow()
    {
        var controller = new DialogueOverlayVisibilityController();
        controller.ObserveNoDialogue(autoHideEnabled: true, latestTranslationOrder: 0);
        Assert.False(controller.IsVisible);

        controller.AutoHideSettingChanged(autoHideEnabled: false);

        Assert.True(controller.IsVisible);
    }
}
