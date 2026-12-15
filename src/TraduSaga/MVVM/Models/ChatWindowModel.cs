using System;
using System.Collections.Generic;
using System.Drawing;
using TraduSaga.Configuration;
using TraduSaga.Infrastructure;
using TraduSaga.Processing;

namespace TraduSaga.MVVM.Models
{
    public class ChatWindowModel
    {
        public ChatWindowConfiguration Configuration { get; set; }
        public ScreenCaptureConfiguration CaptureConfiguration { get; set; }
        public TranslationWindowGeometry WindowGeometry { get; set; }
        public bool TranslationIsRunning => _translationProcessingService.IsStarted;
        public int TranslationHistoryCount => _translationHistory.Count;
        public string CurrentTranslationText => _selectedTranslationIndex >= 0
            ? _translationHistory[_selectedTranslationIndex]
            : null;

        public event EventHandler<ChatItemAddedEventArgs> ChatItemAdded;
        public event EventHandler<ChatFirstItemsRemovedEventArgs> ChatFirstItemsRemoved;
        public event EventHandler InformationalChatItemsRemoved;
        public event EventHandler TranslationSelectionChanged;

        private const int CHAT_MAX_ITEMS = 50;
        private const int CHAT_ITEMS_BUFFER = 20;
        private const int TRANSLATION_HISTORY_MAX_ITEMS = 25;

        private int _chatItemsCount;
        private readonly List<TextTypes> _chatItemTypes = new List<TextTypes>();
        private readonly List<string> _translationHistory = new List<string>(TRANSLATION_HISTORY_MAX_ITEMS);
        private readonly List<long> _translationOrders = new List<long>(TRANSLATION_HISTORY_MAX_ITEMS);
        private int _selectedTranslationIndex = -1;
        private long _nextTranslationOrder;

        private readonly IProcessingService _translationProcessingService;

        public ChatWindowModel(ChatWindowConfiguration configuration, ScreenCaptureConfiguration captureConfiguration,
            TranslationWindowGeometry windowGeometry,
            IProcessingService translationProcessingService)
        {
            this.Configuration = configuration;
            this.CaptureConfiguration = captureConfiguration;
            this.WindowGeometry = windowGeometry;
            this._translationProcessingService = translationProcessingService;
            this._chatItemsCount = 0;
        }

        public void AddChatItem(string text, TextTypes textType)
        {
            _chatItemTypes.Add(textType);
            _chatItemsCount++;
            ChatItemAdded?.Invoke(this, new ChatItemAddedEventArgs(text, textType));
            if (CHAT_MAX_ITEMS < _chatItemsCount)
            {
                RemoveFirstChatItems(_chatItemsCount - CHAT_MAX_ITEMS + CHAT_ITEMS_BUFFER);
            }
        }

        public void ClearAllChatItems()
        {
            RemoveFirstChatItems(_chatItemsCount);
            ClearTranslationHistory();
        }

        public void AddTranslation(string text)
        {
            AddTranslation(text, ++_nextTranslationOrder);
        }

        public void AddTranslation(string text, long order)
        {
            ClearInformationalChatItems();
            _nextTranslationOrder = Math.Max(_nextTranslationOrder, order);

            var wasFollowingLatest = _selectedTranslationIndex < 0
                || _selectedTranslationIndex == _translationHistory.Count - 1;

            var insertionIndex = _translationOrders.FindIndex(existingOrder => existingOrder > order);
            if (insertionIndex < 0)
            {
                insertionIndex = _translationHistory.Count;
            }

            _translationHistory.Insert(insertionIndex, text);
            _translationOrders.Insert(insertionIndex, order);
            if (wasFollowingLatest)
            {
                _selectedTranslationIndex = _translationHistory.Count - 1;
            }
            else if (insertionIndex <= _selectedTranslationIndex)
            {
                _selectedTranslationIndex++;
            }

            var selectionWasRemoved = false;
            if (_translationHistory.Count > TRANSLATION_HISTORY_MAX_ITEMS)
            {
                selectionWasRemoved = !wasFollowingLatest && _selectedTranslationIndex == 0;
                _translationHistory.RemoveAt(0);
                _translationOrders.RemoveAt(0);
                if (selectionWasRemoved)
                {
                    _selectedTranslationIndex = 0;
                }
                else
                {
                    _selectedTranslationIndex--;
                }
            }

            if (wasFollowingLatest || selectionWasRemoved)
            {
                TranslationSelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool NavigateTranslationHistory(int direction)
        {
            if (_translationHistory.Count == 0 || direction == 0)
            {
                return false;
            }

            var nextIndex = Math.Clamp(_selectedTranslationIndex + Math.Sign(direction),
                0, _translationHistory.Count - 1);
            if (nextIndex == _selectedTranslationIndex)
            {
                return false;
            }

            _selectedTranslationIndex = nextIndex;
            TranslationSelectionChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        public void ClearTranslationHistory()
        {
            if (_translationHistory.Count == 0)
            {
                return;
            }

            _translationHistory.Clear();
            _translationOrders.Clear();
            _nextTranslationOrder = 0;
            _selectedTranslationIndex = -1;
            TranslationSelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ClearInformationalChatItems()
        {
            var removedCount = _chatItemTypes.RemoveAll(type => type == TextTypes.Info);
            if (removedCount == 0)
            {
                return;
            }

            _chatItemsCount -= removedCount;
            InformationalChatItemsRemoved?.Invoke(this, EventArgs.Empty);
        }

        public void RemoveFirstChatItems(int count)
        {
            var numberToRemove = Math.Clamp(count, 0, _chatItemTypes.Count);
            if (numberToRemove > 0)
            {
                _chatItemTypes.RemoveRange(0, numberToRemove);
                _chatItemsCount -= numberToRemove;
            }

            ChatFirstItemsRemoved?.Invoke(this, new ChatFirstItemsRemovedEventArgs(numberToRemove));
        }

        public void StartTranslation()
        {
            if (TranslationIsRunning)
            {
                return;
            }

            ClearAllChatItems();
            _translationProcessingService.StartProcessing();
        }

        public void OnceTranslation(RectangleF captureArea)
        {
            _translationProcessingService.ProcessOnce(captureArea);
        }

        public void EndTranslation()
        {
            if (!TranslationIsRunning)
            {
                return;
            }

            ClearTranslationHistory();
            _translationProcessingService.StopProcessing();
        }
    }
}
