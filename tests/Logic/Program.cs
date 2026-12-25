using AFKNotifier.Speech;

var failed = 0;

void Check(bool ok, string what)
{
    Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}");
    failed += ok ? 0 : 1;
}

HeardWord[] Words(string text) => text.Split(' ').Select(part => part.Split(':')).Select(part => new HeardWord(part[0], float.Parse(part[1]))).ToArray();
var step = TimeSpan.FromMilliseconds(50);

Check(TriggerDetector.Matches("going a f k for a minute", "AFK"), "spelled letters match AFK");
Check(TriggerDetector.Matches("a eff kay", "AFK"), "letter names match AFK");
Check(TriggerDetector.Matches("be are be", "BRB"), "letter names match BRB");
Check(!TriggerDetector.Matches("i ate a cake", "AFK"), "other words do not match AFK");
Check(!TriggerDetector.Matches("yes", "Yeah"), "yes is not yeah");
Check(TriggerDetector.Find(["well", "i'm", "here", "now"], "I'm here") == (1, 2), "phrase with an apostrophe is found in place");
Check(TriggerDetector.Matches("i am still here", "Still here!"), "punctuation in the trigger is ignored");

var tracker = new TriggerTracker("Yeah");
Check(Enumerable.Range(0, 5).All(_ => !tracker.Partial("yeah", step)), "a short live guess is not enough");
Check(!tracker.Partial("yes", step) && !tracker.Partial("yeah", step), "a changed guess starts over");
var grown = Enumerable.Range(0, 8).Any(index => tracker.Partial(index < 4 ? "yeah" : "yeah i think", step));
Check(grown, "a live guess that stays while the sentence grows counts");
Check(new TriggerTracker("Yeah").Final(Words("yeah:0.74")) is not null, "a sure final counts");
Check(new TriggerTracker("Yeah").Final(Words("yeah:0.30 okay:1.00 sure:1.00")) is null, "other sure words do not carry a weak trigger");
Check(new TriggerTracker("Yeah").Spotted(Words("yeah:0.82 [unk]:1.00")) is null, "a weak spot does not count");
Check(new TriggerTracker("Yeah").Spotted(Words("yeah:0.40 [unk]:1.00 yeah:1.00")) is not null, "a second, sure spot counts");

bool Known(string word) => "a f k yeah i'm here still".Split(' ').Contains(word);
Check(TriggerGrammar.Resolve("AFK", Known).Phrase == "a f k", "AFK is listened for as letters");
Check(TriggerGrammar.Resolve("Yeah", Known).Phrase == "yeah", "a known word stays a word");
Check(TriggerGrammar.Resolve("I\u2019m here!", Known).Phrase == "i'm here", "typed punctuation is cleaned");
Check(TriggerGrammar.Resolve("merrickbro", Known).UnknownWord == "merrickbro", "an unknown word is named");
Check(TriggerGrammar.Build("i'm here").StartsWith("[\"i'm here\","), "an apostrophe reaches the recognizer as typed");

return failed == 0 ? 0 : 1;
