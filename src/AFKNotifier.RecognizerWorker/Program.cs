using System.IO.Compression;
using System.Text.Json;
using AFKNotifier.Speech;
using Vosk;

namespace AFKNotifier.RecognizerWorker;

internal static class Program
{
    private const int SampleRate = 16000;
    private const string ModelName = "vosk-model-small-en-us-0.15";
    private const string ModelDownloadUrl = "https://alphacephei.com/vosk/models/vosk-model-small-en-us-0.15.zip";

    private static readonly string ModelsRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AFK Notifier",
        "Models");

    private static readonly string ModelPath = Path.Combine(ModelsRoot, ModelName);

    private static async Task<int> Main(string[] args)
    {
        try
        {
            var trigger = args.Length > 0 ? args[0].Trim() : string.Empty;
            if (trigger.Length == 0)
            {
                throw new ArgumentException("No trigger phrase was given.");
            }

            global::Vosk.Vosk.SetLogLevel(-1);
            var modelPath = await EnsureModelAsync();

            using var model = new Model(modelPath);
            var (phrase, unknownWord) = TriggerGrammar.Resolve(trigger, word => model.FindWord(word) >= 0);
            if (phrase is null)
            {
                throw new ArgumentException($"The speech model does not know \"{unknownWord}\". Pick another trigger phrase.");
            }

            using var recognizer = new VoskRecognizer(model, SampleRate);
            recognizer.SetWords(true);
            using var spotter = new VoskRecognizer(model, SampleRate, TriggerGrammar.Build(phrase));
            spotter.SetWords(true);

            WriteMessage(new { type = "ready" });
            await ListenAsync(recognizer, spotter, trigger);
            return 0;
        }
        catch (Exception exception)
        {
            WriteMessage(new
            {
                type = "error",
                message = exception.Message
            });
            return 1;
        }
    }

    private static async Task ListenAsync(VoskRecognizer recognizer, VoskRecognizer spotter, string trigger)
    {
        var tracker = new TriggerTracker(trigger);
        var lastPartial = string.Empty;
        var buffer = new byte[SampleRate * sizeof(short) / 20];
        await using var input = Console.OpenStandardInput();

        while (true)
        {
            var length = await input.ReadAtLeastAsync(buffer, buffer.Length, false);
            length -= length % sizeof(short);
            if (length == 0)
            {
                break;
            }

            if (spotter.AcceptWaveform(buffer, length))
            {
                ReportSpotted(tracker, spotter.Result(), trigger);
            }

            if (recognizer.AcceptWaveform(buffer, length))
            {
                lastPartial = string.Empty;
                ReportFinal(tracker, recognizer.Result());
                continue;
            }

            var partial = ParsePartial(recognizer.PartialResult());
            var verified = tracker.Partial(partial, TimeSpan.FromSeconds((double)length / sizeof(short) / SampleRate));
            if (partial.Length > 0 && partial != lastPartial)
            {
                WriteMessage(new { type = "partial", text = partial, confidence = 0f, matches = tracker.Heard });
            }

            lastPartial = partial;
            if (verified)
            {
                WriteMessage(new { type = "trigger", text = partial, confidence = 0f });
            }
        }

        ReportSpotted(tracker, spotter.FinalResult(), trigger);
        ReportFinal(tracker, recognizer.FinalResult());
    }

    private static void ReportFinal(TriggerTracker tracker, string json)
    {
        var words = ParseWords(json);
        if (words.Length == 0)
        {
            return;
        }

        var text = string.Join(' ', words.Select(word => word.Text));
        var match = tracker.Final(words);
        WriteMessage(new { type = "final", text, confidence = words.Average(word => word.Confidence), matches = match is not null });
        if (match is { } confidence)
        {
            WriteMessage(new { type = "trigger", text, confidence });
        }
    }

    private static void ReportSpotted(TriggerTracker tracker, string json, string trigger)
    {
        if (tracker.Spotted(ParseWords(json)) is { } confidence)
        {
            WriteMessage(new { type = "trigger", text = trigger, confidence });
        }
    }

    private static string ParsePartial(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty("partial", out var text) ? text.GetString()?.Trim() ?? string.Empty : string.Empty;
    }

    private static HeardWord[] ParseWords(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("result", out var words))
        {
            return [];
        }

        return words
            .EnumerateArray()
            .Select(word => new HeardWord(word.GetProperty("word").GetString() ?? string.Empty, word.GetProperty("conf").GetSingle()))
            .ToArray();
    }

    private static async Task<string> EnsureModelAsync()
    {
        if (IsModelValid(ModelPath))
        {
            return ModelPath;
        }

        Directory.CreateDirectory(ModelsRoot);

        var archivePath = Path.Combine(ModelsRoot, ModelName + ".zip.download");
        var extractRoot = Path.Combine(ModelsRoot, ModelName + ".extract");

        if (File.Exists(archivePath))
        {
            File.Delete(archivePath);
        }

        if (Directory.Exists(extractRoot))
        {
            Directory.Delete(extractRoot, true);
        }

        try
        {
            using var httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(15)
            };
            using var response = await httpClient.GetAsync(ModelDownloadUrl, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            await using (var source = await response.Content.ReadAsStreamAsync())
            await using (var destination = File.Create(archivePath))
            {
                await source.CopyToAsync(destination);
            }

            if (new FileInfo(archivePath).Length < 20_000_000)
            {
                throw new InvalidDataException("The downloaded Vosk model archive is incomplete.");
            }

            Directory.CreateDirectory(extractRoot);
            ZipFile.ExtractToDirectory(archivePath, extractRoot, true);

            var extractedModel = Path.Combine(extractRoot, ModelName);
            if (!IsModelValid(extractedModel))
            {
                throw new InvalidDataException("The extracted Vosk model is incomplete.");
            }

            if (Directory.Exists(ModelPath))
            {
                Directory.Delete(ModelPath, true);
            }

            Directory.Move(extractedModel, ModelPath);
            return ModelPath;
        }
        finally
        {
            if (File.Exists(archivePath))
            {
                File.Delete(archivePath);
            }

            if (Directory.Exists(extractRoot))
            {
                Directory.Delete(extractRoot, true);
            }
        }
    }

    private static bool IsModelValid(string modelPath)
    {
        return File.Exists(Path.Combine(modelPath, "am", "final.mdl")) &&
            File.Exists(Path.Combine(modelPath, "conf", "model.conf"));
    }

    private static void WriteMessage(object message)
    {
        Console.Out.WriteLine(JsonSerializer.Serialize(message));
        Console.Out.Flush();
    }
}
