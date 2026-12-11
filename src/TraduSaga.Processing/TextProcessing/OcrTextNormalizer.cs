using System.Collections.Generic;
using System.Text;
using TraduSaga.Infrastructure.Constants;
using TraduSaga.Utils;

namespace TraduSaga.Processing.TextProcessing
{
    internal static class OcrTextNormalizer
    {
        private static readonly IReadOnlyDictionary<string, string> Replacers = new Dictionary<string, string>()
        {
            { "，", "," },
            { " 、", "," },
            { "！", "!" },
            { "？", "?" },
            { "；", ";" },
            { "：", ":" },
            { "（", "(" },
            { "）", ")" },
            { "［", "[" },
            { "］", "]" },
            { "【", "[" },
            { "】", "]" },
            { "、", "," },
            { "…", "..." },
            { "⸺", "-" },
            { "．", ". " },
            { "♪", "" },
            { "〟", "\"" },
            { "〝", "\"" },
            { "”", "\"" },
            { "“", "\"" },
            { "・・・", "..." },
            { "‥", ".." },
            { "`", "'" },
            { "—", "-" },
            { "′", "'" },
            { "０", "0" },
            { "１", "1" },
            { "２", "2" },
            { "３", "3" },
            { "４", "4" },
            { "５", "5" },
            { "６", "6" },
            { "７", "7" },
            { "８", "8" },
            { "９", "9" },
        };

        public static string Normalize(IEnumerable<string> textLines, bool useEndPunctuation)
        {
            var result = new StringBuilder();
            foreach (var textLine in textLines)
            {
                var line = NormalizeLine(textLine).Trim('-', ' ');
                if (line.Length > 1 && line[0] == line[^1] && (line[0] == '\'' || line[0] == '"'))
                {
                    line = line[1..^1];
                }

                line = RegexStorage.EndDotRegex.Replace(RegexStorage.StartDotRegex.Replace(line, string.Empty),
                    string.Empty);

                if (!string.IsNullOrWhiteSpace(line))
                {
                    result.Append((result.Length > 0 ? " " : string.Empty) + line);
                }
            }

            var normalizedText = result.ToString().Trim();
            if (useEndPunctuation && normalizedText.Length > 0 && !normalizedText[^1].IsSeparator())
            {
                normalizedText += ".";
            }

            return RegexStorage.MultipleSpacesRegex.Replace(normalizedText, " ");
        }

        private static string NormalizeLine(string text)
        {
            var result = new StringBuilder(text.Length);
            foreach (var character in text)
            {
                var key = character.ToString();
                result.Append(Replacers.TryGetValue(key, out var replacement) ? replacement : key);
            }

            return result.ToString();
        }
    }
}
