namespace AFKNotifier.Speech;

public readonly record struct HeardWord(string Text, float Confidence);

public sealed class TriggerTracker(string triggerPhrase)
{
    private const float FreeFinalConfidence = 0.55f;
    private const float SpottedConfidence = 0.85f;

    private static readonly TimeSpan PartialHold = TimeSpan.FromMilliseconds(350);

    private TimeSpan _heldFor;

    public bool Heard { get; private set; }

    public bool Partial(string text, TimeSpan audio)
    {
        Heard = TriggerDetector.Matches(text, triggerPhrase);
        _heldFor = Heard ? _heldFor + audio : TimeSpan.Zero;
        return _heldFor >= PartialHold;
    }

    public float? Final(IReadOnlyList<HeardWord> words)
    {
        Heard = false;
        _heldFor = TimeSpan.Zero;
        return Match(words, FreeFinalConfidence, matched => matched.Average(word => word.Confidence));
    }

    public float? Spotted(IReadOnlyList<HeardWord> words)
    {
        return Match(words, SpottedConfidence, matched => matched.Min(word => word.Confidence));
    }

    private float? Match(IReadOnlyList<HeardWord> words, float minimum, Func<IEnumerable<HeardWord>, float> measure)
    {
        var rest = words;
        while (TriggerDetector.Find(rest.Select(word => word.Text).ToArray(), triggerPhrase) is var (start, count))
        {
            var confidence = measure(rest.Skip(start).Take(count));
            if (confidence >= minimum)
            {
                return confidence;
            }

            rest = rest.Skip(start + 1).ToArray();
        }

        return null;
    }
}
