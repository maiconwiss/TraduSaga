using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using TraduSaga.Infrastructure.Constants;
using TraduSaga.Infrastructure.Language;
using TraduSaga.Infrastructure.MachineLearning;
using TraduSaga.Utils;

namespace TraduSaga.Processing.TextProcessing
{
    public class TextValidityPredictor : IDisposable
    {
        public Languages Language
        {
            get => _language;
            set
            {
                _language = value;
                Init();
            }
        }

        private Languages _language;
        private LanguageDescriptor _languageDescriptor;
        private Regex _langAlphabetRegex;
        private TextTokenizer _textTokenizer;

        private readonly IPredictor<InputTextPrediction, OutputTextPrediction> _validityPredictor;
        private readonly LanguageService _languageService;
        private readonly string _predictionModelsPath = Path.Combine(Global.ModelsPath, "Prediction");
        private readonly ILogger _logger;
        private readonly ManualResetEvent _sync = new ManualResetEvent(false);
        private readonly object _predictorLock = new object();

        public TextValidityPredictor(IPredictor<InputTextPrediction, OutputTextPrediction> validityPredictor, LanguageService languageService, 
            ILogger<TextValidityPredictor> logger)
        {
            this._validityPredictor = validityPredictor;
            this._languageService = languageService;
            this._logger = logger;
        }
        
        public float Predict(string[] textLines, out string validatedText)
        {
            const int PREDICT_ATTEMPTS = 3;
            validatedText = string.Join(' ', textLines);
            if (string.IsNullOrWhiteSpace(validatedText) || !_langAlphabetRegex.IsMatch(validatedText))
            {
                return 0.0f;
            }

            validatedText = OcrTextNormalizer.Normalize(textLines, _languageDescriptor.UseEndPunctuation);
            if (_textTokenizer != null)
            {
                validatedText = _textTokenizer.Tokenize(validatedText);
            }

            var curAttempt = 0;
            if (!_validityPredictor.Loaded)
            {
                _sync.WaitOne(6000);
            }

            while (true)
            {
                curAttempt++;
                try
                {
                    lock (_predictorLock)
                    {
                        return _validityPredictor.PredictResult(new InputTextPrediction() { Text = validatedText }).Validity;
                    }
                }
                catch (Exception)
                {
                    if (curAttempt >= PREDICT_ATTEMPTS)
                    {
                        return default(float);
                    }
                }
            }
        }

        private void Init()
        {
            _sync.Reset();
            _logger.LogTrace($"Initialization prediction model (lang: {Language})");
            _languageDescriptor = _languageService.GetLanguageDescriptor(Language);
            var modelPath = Path.Combine(_predictionModelsPath, _languageDescriptor.TextScorePredictorModel);

            try
            {
                lock (_predictorLock)
                {
                    _validityPredictor.LoadModel(modelPath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Predictor model loading error");
                throw;
            }

            _sync.Set();
            _langAlphabetRegex = BuildAlphabetRegex(_languageDescriptor.SupportedNamedBlocks);
            _textTokenizer = _languageDescriptor.UseWordTokenizer ? new TextTokenizer(_languageDescriptor.Code) : null;
        }

        private Regex BuildAlphabetRegex(string[] supportedNamedBlocks)
        {
            var supportedBlocks = string.Join('|', supportedNamedBlocks.Select(block => $@"(\p{{{block}}})"));

            return new Regex($@"(?={supportedBlocks})(?=[^\d\W])", RegexOptions.Compiled);
        }

        public void Dispose()
        {
            lock (_predictorLock)
            {
                _validityPredictor?.Dispose();
            }
        }
    }
}
