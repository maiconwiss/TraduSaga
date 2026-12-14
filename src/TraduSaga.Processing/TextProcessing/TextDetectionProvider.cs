using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using TraduSaga.Infrastructure.Constants;
using TraduSaga.Infrastructure.Language;
using TraduSaga.OCR;
using TraduSaga.Processing.Configuration;
using TraduSaga.Processing.Exceptions;
using static System.Threading.Tasks.Task;

namespace TraduSaga.Processing.TextProcessing
{
    public class TextDetectionProvider : IDisposable
    {
        public Languages Language
        {
            get => _textValidityPredictor.Language;
            set
            {
                _textValidityPredictor.Language = value;
                _languageDescriptor = _languageService.GetLanguageDescriptor(value);
            }
        }

        private LanguageDescriptor _languageDescriptor;

        private readonly TextValidityPredictor _textValidityPredictor;
        private readonly LanguageService _languageService;
        private readonly TextProcessingConfiguration _configuration;
        
        public TextDetectionProvider(TextValidityPredictor textValidityPredictor, LanguageService languageService, 
            TextProcessingConfiguration configuration)
        {
            this._textValidityPredictor = textValidityPredictor;
            this._languageService = languageService;
            this._configuration = configuration;
        }

        public virtual TextDetectionResult GetText(IOCREngine ocrEngine, byte[] img, RectangleF captureArea = default,
            RectangleF speakerArea = default, Func<string[], string[]> lineFilter = null)
        {
            try
            {
                var ocrLines = ocrEngine.GetTextLines(img);
                var (detectedLines, speakerText) = SpeakerAreaTextFilter.Split(
                    ocrLines, captureArea, speakerArea, _languageDescriptor.UseSpaceRemover);
                detectedLines = lineFilter?.Invoke(detectedLines) ?? detectedLines;
                if (detectedLines.Length == 0)
                {
                    return new TextDetectionResult(ocrEngine, _languageDescriptor)
                    {
                        TextLines = Array.Empty<string>(),
                        Text = string.Empty,
                        ValidatedText = string.Empty,
                        SpeakerText = speakerText
                    };
                }

                return CreateResult(ocrEngine, detectedLines, speakerText);
            }
            catch (Exception ex)
            {
                throw new TextDetectionException("Text detection failed", ocrEngine.GetType(), ex);
            }
        }

        internal TextDetectionResult RetainStableLines(TextDetectionResult result, string[] stableLines)
        {
            var retainedLines = FilterStableLines(result.TextLines, stableLines);

            return retainedLines.Length == 0
                ? null
                : CreateResult(result.SourceEngine, retainedLines, result.SpeakerText);
        }

        internal static string[] FilterStableLines(string[] lines, string[] stableLines)
        {
            var stableKeys = stableLines
                .Select(OcrLineTemporalConsensus.NormalizeLine)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            return lines
                .Where(line => stableKeys.Contains(OcrLineTemporalConsensus.NormalizeLine(line)))
                .ToArray();
        }

        private TextDetectionResult CreateResult(IOCREngine ocrEngine, string[] detectedLines, string speakerText)
        {
            var resultText = PreProcessTextLines(detectedLines);
            var scorePrediction = _textValidityPredictor.Predict(detectedLines, out var validatedText);

            return new TextDetectionResult(ocrEngine, _languageDescriptor)
            {
                TextLines = detectedLines,
                ValidityScore = scorePrediction,
                Text = _configuration.KeepFormatting ? string.Join(Environment.NewLine, detectedLines) : resultText,
                ValidatedText = validatedText,
                SpeakerText = speakerText
            };
        }

        public virtual Task<TextDetectionResult> GetTextAsync(IOCREngine ocrEngine, byte[] img, RectangleF captureArea = default,
            RectangleF speakerArea = default, Func<string[], string[]> lineFilter = null)
        {
            return Factory.StartNew(() => GetText(ocrEngine, img, captureArea, speakerArea, lineFilter));
        }

        private string PreProcessTextLines(IEnumerable<string> textLines)
        {
            return RegexStorage.MultipleSpacesRegex.Replace(string.Join(' ', textLines), " ");
        }

        public void Dispose()
        {
            _textValidityPredictor.Dispose();
        }
    }
}
