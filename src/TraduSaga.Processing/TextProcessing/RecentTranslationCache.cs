#nullable enable

using System;
using System.Collections.Generic;

namespace TraduSaga.Processing.TextProcessing
{
    internal sealed class RecentTranslationCache
    {
        private const int Capacity = 20;
        private readonly object _lock = new object();
        private readonly Dictionary<string, string> _translations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<string> _insertionOrder = new Queue<string>();

        public void Store(string dialogue, string translation)
        {
            lock (_lock)
            {
                if (!_translations.ContainsKey(dialogue))
                {
                    _insertionOrder.Enqueue(dialogue);
                }

                _translations[dialogue] = translation;
                while (_translations.Count > Capacity)
                {
                    _translations.Remove(_insertionOrder.Dequeue());
                }
            }
        }

        public bool TryGetDisplayText(string dialogue, string? speaker, out string? displayText)
        {
            lock (_lock)
            {
                if (!_translations.TryGetValue(dialogue, out var translation))
                {
                    displayText = null;
                    return false;
                }

                displayText = string.IsNullOrWhiteSpace(speaker)
                    ? translation
                    : speaker + Environment.NewLine + translation;
                return true;
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                _translations.Clear();
                _insertionOrder.Clear();
            }
        }
    }
}
