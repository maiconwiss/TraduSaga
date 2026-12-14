using System;
using System.Collections.Generic;
using System.Linq;

namespace TraduSaga.Processing.TextProcessing
{
    internal sealed class OcrLineTemporalConsensus
    {
        private const int OBSERVATION_WINDOW_SIZE = 3;
        private const int MINIMUM_OBSERVATION_COUNT = 2;

        private readonly Queue<string> _observations = new Queue<string>();

        public bool HasCurrentText { get; private set; }

        public string[] Observe(string[] lines)
        {
            var currentLines = lines.Where(line => !string.IsNullOrWhiteSpace(line)).ToArray();
            var currentText = string.Join(' ', currentLines.Select(NormalizeLine));

            _observations.Enqueue(currentText);
            if (_observations.Count > OBSERVATION_WINDOW_SIZE)
            {
                _observations.Dequeue();
            }

            HasCurrentText = currentLines.Length > 0;
            if (_observations.Count < MINIMUM_OBSERVATION_COUNT)
            {
                return Array.Empty<string>();
            }

            return currentLines
                .Where(line => _observations.Count(observation => ContainsNormalizedLine(
                    observation, NormalizeLine(line))) >= MINIMUM_OBSERVATION_COUNT)
                .ToArray();
        }

        private static bool ContainsNormalizedLine(string observation, string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return false;
            }

            var startIndex = 0;
            while ((startIndex = observation.IndexOf(line, startIndex, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                var endIndex = startIndex + line.Length;
                var startsAtBoundary = startIndex == 0 || char.IsWhiteSpace(observation[startIndex - 1]);
                var endsAtBoundary = endIndex == observation.Length || char.IsWhiteSpace(observation[endIndex]);
                if (startsAtBoundary && endsAtBoundary)
                {
                    return true;
                }

                startIndex++;
            }

            return false;
        }

        public static string NormalizeLine(string line)
        {
            var normalized = OcrTextNormalizer.Normalize(new[] { line }, useEndPunctuation: false).Trim();
            while (normalized.Length > 0 && char.IsPunctuation(normalized[^1]))
            {
                normalized = normalized[..^1].TrimEnd();
            }

            return normalized;
        }
    }
}
