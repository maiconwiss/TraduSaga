using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using TraduSaga.Infrastructure.Constants;
using TraduSaga.Infrastructure.Language;
using TraduSaga.Infrastructure.MachineLearning;
using TraduSaga.Processing.TextProcessing;
using Xunit.Abstractions;

namespace TraduSaga.IntegrationTests;

public sealed class TextValidityPerformanceTests(ITestOutputHelper output)
{
    private const int WarmupIterations = 30;
    private const int IterationsPerSample = 1500;
    private const int SampleCount = 9;

    [PerformanceFact]
    [Trait("Category", "Performance")]
    public void MeasureConsensusAndAggregateValidationAcrossDialogueSizes()
    {
        var repositoryRoot = FindRepositoryRoot();
        var previousModelsPath = Global.ModelsPath;
        Global.ModelsPath = Path.Combine(repositoryRoot, "models");
        var predictor = new TextValidityPredictor(
            new MlPredictor<InputTextPrediction, OutputTextPrediction>(),
            new LanguageService(new LanguageDescriptorFactory()),
            NullLogger<TextValidityPredictor>.Instance);

        try
        {
            predictor.Language = Languages.English;
            var dialogueSizes = new[] { 1, 2, 4, 8, 16, 32 };
            var lines = new[]
            {
                "The ancient gate opens.",
                "A traveler waits beside the road.",
                "The keeper remembers the old kingdom.",
                "A silver lantern shines in the rain.",
                "The northern bridge remains guarded.",
                "The village prepares for the festival.",
                "A distant bell announces the morning.",
                "The story continues beyond the mountains."
            };

            output.WriteLine("Lines | Aggregate-only ms | Consensus-only ms | Consensus + aggregate ms | Impact vs aggregate");
            foreach (var lineCount in dialogueSizes)
            {
                var dialogueLines = Enumerable.Range(0, lineCount)
                    .Select(index => $"{lines[index % lines.Length]} {index}")
                    .ToArray();
                Action aggregateOnly = () => predictor.Predict(dialogueLines, out _);
                var consensus = new OcrLineTemporalConsensus();
                consensus.Observe(dialogueLines);
                consensus.Observe(dialogueLines);
                Action consensusOnly = () => consensus.Observe(dialogueLines);
                Action consensusAndAggregate = () =>
                {
                    var stableLines = consensus.Observe(dialogueLines);
                    predictor.Predict(stableLines, out _);
                };
                Action[] measurements = [aggregateOnly, consensusOnly, consensusAndAggregate];

                for (var warmup = 0; warmup < WarmupIterations; warmup++)
                {
                    foreach (var measurement in measurements)
                    {
                        measurement();
                    }
                }

                var medians = MeasureMedianMilliseconds(measurements);
                var impactPercent = medians[0] == 0
                    ? double.NaN
                    : (medians[2] - medians[0]) / medians[0] * 100;

                output.WriteLine(
                    $"{lineCount} | {medians[0]:F3} | {medians[1]:F3} | {medians[2]:F3} | {impactPercent:+0.0;-0.0;0.0}%");
            }
        }
        finally
        {
            predictor.Dispose();
            Global.ModelsPath = previousModelsPath;
        }
    }

    private static double[] MeasureMedianMilliseconds(Action[] actions)
    {
        var samples = new double[actions.Length][];
        for (var actionIndex = 0; actionIndex < actions.Length; actionIndex++)
        {
            samples[actionIndex] = new double[SampleCount];
        }

        for (var sample = 0; sample < SampleCount; sample++)
        {
            for (var offset = 0; offset < actions.Length; offset++)
            {
                var actionIndex = (sample + offset) % actions.Length;
                samples[actionIndex][sample] = MeasureBatch(actions[actionIndex]);
            }
        }

        var medians = new double[actions.Length];
        for (var actionIndex = 0; actionIndex < actions.Length; actionIndex++)
        {
            Array.Sort(samples[actionIndex]);
            medians[actionIndex] = samples[actionIndex][SampleCount / 2];
        }

        return medians;
    }

    private static double MeasureBatch(Action action)
    {
        var stopwatch = Stopwatch.StartNew();
        for (var iteration = 0; iteration < IterationsPerSample; iteration++)
        {
            action();
        }

        return stopwatch.Elapsed.TotalMilliseconds / IterationsPerSample;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            var modelPath = Path.Combine(directory.FullName, "models", "prediction", "eng");
            if (File.Exists(modelPath))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not find models/prediction/eng. Restore the repository's local LFS models before running the performance benchmark.");
    }
}

public sealed class PerformanceFactAttribute : FactAttribute
{
    public PerformanceFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("TRADUSAGA_RUN_PERFORMANCE_TESTS") != "1")
        {
            Skip = "Set TRADUSAGA_RUN_PERFORMANCE_TESTS=1 to run local model performance benchmarks.";
        }
    }
}
