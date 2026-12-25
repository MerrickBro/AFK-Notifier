using System.Text.Encodings.Web;
using System.Text.Json;

namespace AFKNotifier.Speech;

public static class TriggerGrammar
{
    private static readonly JsonSerializerOptions PlainText = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly string[] CommonWords =
    [
        "yes", "no", "hey", "hi", "here", "hear", "there", "where", "we", "he", "she", "they", "you", "me",
        "it", "is", "are", "was", "were", "be", "the", "a", "an", "and", "or", "but", "so", "i", "i'm",
        "that", "this", "what", "who", "why", "how", "when", "go", "going", "again", "get", "got", "back",
        "right", "okay", "well", "now", "then", "all", "out", "up", "on", "in", "of", "for", "to", "at",
        "my", "your", "do", "don't", "not", "know", "think", "like", "just", "one", "can", "could", "would",
        "will", "good", "day", "time"
    ];

    public static (string? Phrase, string? UnknownWord) Resolve(string triggerPhrase, Func<string, bool> isKnown)
    {
        var words = triggerPhrase
            .ToLowerInvariant()
            .Replace('\u2019', '\'')
            .Split([' ', '-', '/', '.'], StringSplitOptions.RemoveEmptyEntries)
            .Select(word => new string(word.Where(character => char.IsLetterOrDigit(character) || character == '\'').ToArray()))
            .Where(word => word.Length > 0)
            .ToArray();

        var unknown = words.FirstOrDefault(word => !isKnown(word));
        if (words.Length > 0 && unknown is null)
        {
            return (string.Join(' ', words), null);
        }

        var letters = TriggerDetector.GetAcronym(triggerPhrase)?.ToLowerInvariant().Select(letter => letter.ToString()).ToArray();
        if (letters is not null && letters.All(isKnown))
        {
            return (string.Join(' ', letters), null);
        }

        return (null, unknown ?? triggerPhrase);
    }

    public static string Build(string phrase)
    {
        var used = phrase.Split(' ');
        return JsonSerializer.Serialize(new[] { phrase }.Concat(CommonWords.Except(used)).Append("[unk]"), PlainText);
    }
}
