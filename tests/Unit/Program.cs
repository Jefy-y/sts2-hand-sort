using System.Text.Json;
using HandSort;

const string modId = HandSort.ModEntry.Id;
var assembly = typeof(HandSort.ModEntry).Assembly.GetName();
var path = Path.Combine(AppContext.BaseDirectory, $"{modId}.json");
using var document = JsonDocument.Parse(File.ReadAllText(path));
var manifest = document.RootElement;
string dllVersion = assembly.Version!.ToString(3);
string? manifestVersion = manifest.GetProperty("version").GetString();

Check(assembly.Name == modId && manifest.GetProperty("id").GetString() == modId,
    "The mod ID, DLL name and manifest agree.");
Check(manifestVersion == dllVersion, $"Version match (DLL {dllVersion}, manifest {manifestVersion}).");
Check(manifest.GetProperty("has_dll").GetBoolean() && !manifest.GetProperty("has_pck").GetBoolean(),
    "The manifest describes a DLL-only mod.");
Check(manifest.TryGetProperty("affects_gameplay", out var affectsGameplay) && affectsGameplay.ValueKind == JsonValueKind.False,
    "The manifest explicitly marks Hand Sort as display-only for multiplayer.");
Check(manifest.GetProperty("min_game_version").GetString() == "0.111.1",
    "The minimum game version matches the tested stable release (0.111.1).");
foreach (string field in new[] { "name", "author", "description" })
    Check(!string.IsNullOrWhiteSpace(manifest.GetProperty(field).GetString()), $"The manifest includes {field}.");

var english = HandSort.ModText.For("eng");
Check(english.Loaded == "Loaded." && HandSort.ModText.For(null) == english
    && HandSort.ModText.For("unknown") == english,
    "Unavailable and unknown game languages fall back to English.");
foreach (string code in new[] { "ara", "deu", "esp", "fra", "ind", "ita", "jpn", "kor",
    "pol", "ptb", "rus", "spa", "tha", "tur", "zhs", "zht" })
{
    var text = ModText.For(code);
    string[] captions = [text.SortOff, text.SortOn, text.Type, text.Energy];
    string[] messages = [text.Loaded, text.SortTip, text.RestoreTip, text.RuleTip];
    Check(captions.All(s => !string.IsNullOrWhiteSpace(s)) && text.SortOff != text.SortOn &&
        text.SortOff != english.SortOff && text.SortOn != english.SortOn && text.Type != text.Energy,
        $"Localized sort states and rules for {code}.");
    Check(messages.All(s => !string.IsNullOrWhiteSpace(s)) && text.Loaded != english.Loaded &&
        text.SortTip != english.SortTip && text.RestoreTip != english.RestoreTip && text.RuleTip != english.RuleTip,
        $"Localized load message and tooltips for {code}.");
}
Check(HandSort.ModText.For("zhs").Loaded != HandSort.ModText.For("zht").Loaded,
    "The two Chinese variants stay distinct.");
Check(ModText.For("esp").RuleTip.Contains("costo") && ModText.For("spa").RuleTip.Contains("coste"),
    "Spanish energy costs use regional terms.");

string[] types = ["Modded", "Quest", "Curse", "Status", "Power", "Skill", "Attack", "Other"];
Check(types.OrderBy(type => SortKeys.For(SortRule.Type, type, 1)).SequenceEqual(
        ["Attack", "Skill", "Power", "Status", "Curse", "Quest", "Modded", "Other"]),
    "Unknown types follow the six standard groups in arrival order.");

(string Name, int Amount, bool X)[] costs =
[
    ("missing", -1, false), ("X", -1, true), ("high", int.MaxValue, false),
    ("one", 1, false), ("free", 0, false), ("another X", 0, true)
];
foreach (var rule in Enum.GetValues<SortRule>())
{
    Check(costs.OrderBy(c => SortKeys.For(rule, "Attack", c.Amount, c.X)).Select(c => c.Name)
            .SequenceEqual(["free", "one", "high", "X", "another X", "missing"]),
        $"{rule} puts numbers before X and missing costs, even when X has a numeric amount.");
    DiscountAndRestore(rule);
}

DrawAndTransform();
FullHand();
ReturnFromPreview();
DuplicateCopies();
QueueAndCancel();
BatchDraw();
HiddenSlots();

static void DrawAndTransform()
{
    var cards = new Dictionary<char, (char Name, string Type, int Cost)>
    {
        ['A'] = ('A', "Skill", 1),
        ['B'] = ('B', "Attack", 2),
        ['C'] = ('C', "Power", 0),
        ['D'] = ('D', "Attack", 1)
    };
    var order = new HandOrder<char>();
    (int, int) Type(char id) => SortKeys.For(SortRule.Type, cards[id].Type, cards[id].Cost);
    (int, int) Energy(char id) => SortKeys.For(SortRule.Energy, cards[id].Type, cards[id].Cost);
    char[] Names(char[] hand) => hand.Select(id => cards[id].Name).ToArray();

    var input = "ABC".ToCharArray();
    var hand = order.Arrange(input, Type);
    CheckOrder(hand, "BAC", "Sort the initial hand by type");
    CheckOrder(input, "ABC", "Leave the input sequence unchanged");
    hand = order.Arrange(hand, Energy);
    CheckOrder(hand, "CAB", "Switch to energy");
    CheckOrder(order.Arrange(hand, null), "ABC", "Restore the initial hand");

    hand = order.Arrange([.. hand, 'D'], Type);
    CheckOrder(hand, "DBAC", "Put the cheaper new Attack before B in Type mode");
    hand = order.Arrange(hand, Energy);
    CheckOrder(hand, "CDAB", "Put the one-cost Attack before the one-cost Skill in Energy mode");
    CheckOrder(order.Arrange(hand, null), "ABCD", "Restore the new card to the end");

    cards['B'] = ('E', "Skill", 0);
    hand = order.Arrange(hand, Type);
    CheckOrder(Names(hand), "DEAC", "Sort the transformed holder by its new type and cost");
    hand = order.Arrange(hand, Energy);
    CheckOrder(Names(hand), "ECDA", "Break zero-cost and one-cost ties by type");
    hand = order.Arrange(hand, null);
    CheckOrder(Names(hand), "AECD", "Restore E in B's slot");
    order.Clear();
    hand = order.Arrange(hand, Energy);
    CheckOrder(Names(hand), "ECDA", "Reapply the same rule");
    CheckOrder(Names(order.Arrange(hand, null)), "AECD", "A second toggle restores the same sequence");
}

static void DiscountAndRestore(SortRule rule)
{
    var order = new HandOrder<char>();
    int price = 2;
    (int, int) Cost(char id) => SortKeys.For(rule, "Attack", id == 'A' ? price : 1);
    var hand = order.Arrange(['A', 'B'], Cost);
    CheckOrder(hand, "BA", $"{rule} puts the cheaper Attack first");
    price = 1;
    hand = order.Arrange(hand, Cost);
    CheckOrder(hand, "AB", $"{rule} restores arrival order when a discount equalizes both costs");
    price = 2;
    hand = order.Arrange(hand, Cost);
    CheckOrder(hand, "BA", $"{rule} moves A back when its discount expires");
    order.Clear();
    CheckOrder(order.Arrange(hand, _ => default), "BA", "A new fight seeds from the current hand");
}

static void FullHand()
{
    var order = new HandOrder<char>();
    var hand = order.Arrange("ABCDEFGHIJ".ToCharArray(), id => (-id, 0));
    CheckOrder(hand, "JIHGFEDCBA", "Sort all ten slots");
    CheckOrder(order.Arrange(hand, null), "ABCDEFGHIJ", "Restore all ten slots");
    CheckOrder(order.Arrange([], _ => default), "", "Empty the hand");
    CheckOrder(order.Arrange(['J', 'A'], _ => default), "JA", "An empty layout forgets absent holders");
}

static void ReturnFromPreview()
{
    var order = new HandOrder<char>();
    static (int, int) Type(char id) => SortKeys.For(SortRule.Type, id == 'B' ? "Attack" : "Skill", 1);
    order.Arrange(['A', 'B', 'C'], Type);
    // The preview detaches and returns the same holder between two layouts.
    order.Remove('B');
    var hand = order.Arrange(['A', 'C', 'B'], Type);
    CheckOrder(hand, "BAC", "An upgraded Attack still belongs first");
    CheckOrder(order.Arrange(hand, null), "ACB", "The preview returned B on the right");
}

static void DuplicateCopies()
{
    var order = new HandOrder<Card>(ReferenceEqualityComparer.Instance);
    var first = new Card("Attack");
    var second = new Card("Attack");
    var skill = new Card("Skill");
    var hand = order.Arrange([skill, first, second], card => SortKeys.For(SortRule.Type, card.Type, 1));
    Check(hand.SequenceEqual([first, second, skill], ReferenceEqualityComparer.Instance),
        "Two equal copies retain separate identities and their original tie order.");
    order.Remove(second);
    hand = order.Arrange([second, first, skill], null);
    Check(hand.SequenceEqual([second, skill, first], ReferenceEqualityComparer.Instance),
        "Removing the second copy leaves the first in place.");
}

static void QueueAndCancel()
{
    var order = new HandOrder<char>();
    static (int, int) Cost(char id) => SortKeys.For(SortRule.Energy, "Skill", id switch { 'A' => 1, 'B' => 2, _ => 0 });
    order.Arrange(['A', 'B', 'C'], Cost);
    var hand = order.Arrange(['C', 'A', 'F'], Cost);
    CheckOrder(hand, "CFA", "Draw F between C and A while B is queued");
    hand = order.Arrange(['C', 'F', 'B', 'A'], Cost);
    CheckOrder(hand, "CFAB", "Sort a returning B immediately");
    CheckOrder(order.Arrange(hand, null), "ACBF", "Use the reinsertion index for a queued card");

    order.Clear();
    order.Arrange(['A', 'B', 'C'], Cost);
    order.Remove('B');
    hand = order.Arrange(['C', 'B', 'A'], Cost);
    CheckOrder(hand, "CAB", "The first arrangement after cancelling a drag places B on the right");
    CheckOrder(order.Arrange(hand, null), "ABC", "Restore a cancelled drag");
}

static void BatchDraw()
{
    var order = new HandOrder<char>();
    order.Arrange(['A', 'B', 'C', 'D'], id => (-id, 0));
    var hand = order.Arrange(['F', 'D', 'G', 'C', 'A', 'H'], _ => default);
    CheckOrder(hand, "FAGCDH", "Drop B and insert three draws around the surviving cards");
}

static void HiddenSlots()
{
    var order = new HandOrder<char>();
    var hand = order.Arrange(['A', 'B', 'C', 'D'], id => (-id, 0));
    var evaluated = new List<char>();
    (int, int) Cost(char id)
    {
        evaluated.Add(id);
        return (id == 'E' ? 0 : 1, 0);
    }

    hand = order.Arrange([.. hand, 'E'], Cost, id => id != 'C');
    CheckOrder(hand, "ECABD", "Keep hidden C in its displayed slot when E arrives");
    Check(!evaluated.Contains('C'), "A hidden card needs no sort key.");
    CheckOrder(order.Arrange(hand, id => (id, 0), _ => false), "ECABD", "Keep all hidden slots fixed");
    CheckOrder(order.Arrange(hand, null), "ABCDE", "Reveal C in its original position");
}

static void CheckOrder(char[] actual, string expected, string description)
{
    string result = new(actual);
    bool matches = result == expected;
    Check(matches, matches ? description : $"{description} (expected '{expected}', got '{result}')");
}

static void Check(bool condition, string description)
{
    if (!condition) Environment.ExitCode = 1;
    Console.WriteLine($"{(condition ? "PASS" : "FAIL")}  {description}");
}

internal sealed record Card(string Type);
