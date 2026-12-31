using System.Text.Json;
using HandSort;
using OrderKey = (int, int, int, int);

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
var keywordEnglish = KeywordText.For("eng");
Check(KeywordText.For(null) == keywordEnglish && KeywordText.For("unknown") == keywordEnglish,
    "The keyword panel falls back to English.");
Check(english.Loaded == "Loaded." && HandSort.ModText.For(null) == english
    && HandSort.ModText.For("unknown") == english,
    "Unavailable and unknown game languages fall back to English.");
foreach (string code in new[] { "ara", "deu", "esp", "fra", "ind", "ita", "jpn", "kor",
    "pol", "ptb", "rus", "spa", "tha", "tur", "zhs", "zht" })
{
    var text = ModText.For(code);
    var panel = KeywordText.For(code);
    Check(panel != keywordEnglish && panel.Title != keywordEnglish.Title &&
        new[] { panel.Title, panel.Done, panel.Back, panel.Add, panel.Remove, panel.Move, panel.Other }
            .Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().Count() == 7 &&
        panel.Name(KeywordGroup.Other) == panel.Other &&
        panel.Name(KeywordGroup.Other, compact: true) == panel.Others && panel.Others.Length > 0 &&
        Enumerable.Range(0, 11).All(n => panel.Count(n).Contains(n.ToString())),
        $"Localized keyword order, controls and hand counts for {code}.");
    string[] captions = [text.SortOff, text.SortOn, text.Type, text.Energy, text.Rarity, panel.CompactName,
        text.SortBy, text.Ascending, text.Descending, text.BlockWhileSorting, text.Close];
    string[] modes = [text.CardType, text.EnergyCost, text.Rarity, text.KeywordGroups];
    Check(captions.All(s => !string.IsNullOrWhiteSpace(s)) && captions.Distinct().Count() == captions.Length &&
        text.SortOff != english.SortOff && text.SortOn != english.SortOn && text.Type != text.Energy,
        $"Localized sort states and rules for {code}.");
    Check(modes.All(s => !string.IsNullOrWhiteSpace(s)) && modes.Distinct().Count() == modes.Length &&
        text.Loaded.Length > 0 && text.Loaded != english.Loaded && text.SortBy != english.SortBy &&
        text.Ascending != english.Ascending && text.Descending != english.Descending &&
        text.BlockWhileSorting != english.BlockWhileSorting,
        $"Localized menu labels for {code}.");
}
Check(HandSort.ModText.For("zhs").Loaded != HandSort.ModText.For("zht").Loaded,
    "The two Chinese variants stay distinct.");
Check(ModText.For("esp").EnergyCost.StartsWith("Costo") && ModText.For("spa").EnergyCost.StartsWith("Coste"),
    "Spanish energy costs use regional terms.");

string[] types = ["Modded", "Quest", "Curse", "Status", "Power", "Skill", "Attack", "Other"];
Check(Enum.GetNames<SortRule>().SequenceEqual(["Type", "Energy", "Rarity", "Keywords"]),
    "Type, Energy, Rarity and Keywords are the four available rules.");
Check(types.OrderBy(type => SortKeys.For(new(true, SortRule.Type), type, 1)).SequenceEqual(
        ["Attack", "Skill", "Power", "Status", "Curse", "Quest", "Modded", "Other"]),
    "Unknown types follow the six standard groups in arrival order.");

string[] rarities = ["None", "Token", "Status", "Quest", "Curse", "Event", "Ancient", "Rare", "Uncommon", "Common", "Basic", "Modded"];
Check(rarities.OrderBy(rarity => SortKeys.For(new(true, SortRule.Rarity), "Skill", 1, rarity: rarity)).SequenceEqual(
        ["Basic", "Common", "Uncommon", "Rare", "Ancient", "Status", "Curse", "Event", "Quest", "Token", "None", "Modded"]),
    "Rarity follows the card library for known ranks and puts unranked cards last.");

(string Name, int Amount, bool X)[] costs =
[
    ("missing", -1, false), ("X", -1, true), ("high", int.MaxValue, false),
    ("one", 1, false), ("free", 0, false), ("another X", 0, true)
];
foreach (var rule in Enum.GetValues<SortRule>())
{
    var sorted = costs.OrderBy(c => SortKeys.For(new(true, rule), "Attack", c.Amount, c.X));
    if (rule == SortRule.Energy)
        Check(sorted.Select(c => c.Name).SequenceEqual(["free", "one", "high", "X", "another X", "missing"]),
            "Energy puts numbers before X and missing costs, even when X has a numeric amount.");
    else
        Check(sorted.SequenceEqual(costs), $"{rule} ignores numeric, X and missing costs.");
    DiscountAndRestore(rule);
}

RowEdits();
MultiKeyOrder();
Descending();
DrawAndTransform();
GroupAndRestore(SortRule.Rarity);
GroupAndRestore(SortRule.Keywords);
FullHand();
ReturnFromPreview();
DuplicateCopies();
QueueAndCancel();
BatchDraw();
HiddenSlots();

static void RowEdits()
{
    const SortRule type = SortRule.Type, energy = SortRule.Energy, rarity = SortRule.Rarity, keywords = SortRule.Keywords;
    var initial = new SortPreferences(false, type);
    Check(initial == default && !initial.Enabled && !initial.BlockWhileSorting &&
        initial.Rules.SequenceEqual([type]) && !initial.IsDescending(type) &&
        initial.Groups.SequenceEqual([KeywordGroup.Other, KeywordGroup.Unplayable]),
        "Fresh settings start with ascending Type alone, sorting and blocking off, and Unplayable after Other.");
    Check(new SortPreferences(true, rarity, energy, rarity, (SortRule)999, type)
            .Rules.SequenceEqual([rarity, energy, type]) &&
        new SortPreferences(false, (SortRule)999) == initial,
        "The first occurrence of each rule wins, with Type as the fallback for an empty list.");
    Check(initial.Remove(type) == initial && initial.Add(type) == initial &&
        initial.Add((SortRule)999) == initial && initial.Remove(energy) == initial,
        "The last rule stays active and invalid or duplicate rules are ignored.");
    var all = initial.Add(energy).Add(keywords).Add(rarity).Flip(energy).Flip(type);
    Check(all.HasEnergy && all.HasKeywords && all.IsDescending(type) && all.IsDescending(energy) &&
        !all.IsDescending(rarity) && !all.IsDescending(keywords) && all.Flip(keywords) == all &&
        !initial.HasEnergy && !initial.HasKeywords && !initial.IsDescending(type),
        "Each directional rule changes independently without mutating the old settings.");
    var moved = all.Move(rarity, 0).Move(type, 3);
    Check(moved.Rules.SequenceEqual([rarity, energy, keywords, type]) &&
        moved.Move(type, -1) == moved && moved.Move(type, 4) == moved &&
        moved.Move((SortRule)999, 1) == moved && initial.Move(energy, 0) == initial,
        "Moving a rule inserts it at its final index and ignores invalid destinations and missing rows.");
    var readded = moved.Remove(energy).Add(energy).Move(energy, 1);
    Check(readded.IsDescending(energy) && readded == moved && readded.GetHashCode() == moved.GetHashCode(),
        "Removing and re-adding a rule preserves its direction and value equality.");

    const KeywordGroup other = KeywordGroup.Other, innate = KeywordGroup.Innate, retain = KeywordGroup.Retain;
    Check(initial.Add(keywords).Add(retain).Groups.SequenceEqual([retain, other, KeywordGroup.Unplayable]),
        "Adding Retain to the initial keyword order puts it first and keeps Unplayable last.");
    var groups = SampleGroups().Move(other, 0);
    Check(groups.Remove(other) == groups && groups.Add(innate) == groups &&
        groups.Add((KeywordGroup)999) == groups && groups.Move(retain, 4) == groups &&
        groups.Remove(retain).Add(retain).Groups.SequenceEqual([retain, other, innate, KeywordGroup.Unplayable]),
        "Other cards cannot be removed and new names go just before it.");
    bool Matches(KeywordGroup group) => group is innate or retain;
    Check(groups.FirstMatch(Matches) == innate && groups.Move(retain, 1).FirstMatch(Matches) == retain &&
        groups.Remove(innate).FirstMatch(Matches) == retain &&
        groups.Remove(innate).Remove(retain).FirstMatch(Matches) == other,
        "Other cards never takes a named match, even at the top. The first enabled match wins.");
    Check(groups.FirstMatch(_ => false) == other, "Unmatched cards use Other.");
    var energyOnly = groups.Add(energy).Remove(keywords);
    Check(!energyOnly.HasKeywords && energyOnly.Rules.SequenceEqual([energy]),
        "Removing Keywords leaves only Energy active.");
    var restored = energyOnly.Add(keywords);
    Check(restored.Rules.SequenceEqual([energy, keywords]) &&
        restored.Groups.SequenceEqual([other, innate, retain, KeywordGroup.Unplayable]),
        "Re-adding Keywords places it after Energy and restores the custom group order.");
}

static SortPreferences SampleGroups() => new SortPreferences(true, SortRule.Keywords)
    .Add(KeywordGroup.Innate).Add(KeywordGroup.Retain);

static void MultiKeyOrder()
{
    (string Type, int Cost, string Rarity, KeywordGroup Group)[] cards =
    [
        ("Skill", 1, "Common", KeywordGroup.Retain),
        ("Attack", 1, "Rare", KeywordGroup.Other),
        ("Skill", 2, "Rare", KeywordGroup.Innate),
        ("Skill", 1, "Rare", KeywordGroup.Retain),
        ("Skill", 1, "Rare", KeywordGroup.Innate),
        ("Skill", 1, "Rare", KeywordGroup.Innate),
        ("Skill", 1, "Rare", KeywordGroup.Other),
        ("Attack", 0, "Common", KeywordGroup.Unplayable),
        ("Status", 0, "Common", KeywordGroup.Other)
    ];
    var order = new HandOrder<char>();
    var hand = "ABCDEFGHI".ToCharArray();
    void Expect(SortPreferences prefs, string expected, string reason)
    {
        hand = order.Arrange(hand, id =>
        {
            var card = cards[id - 'A'];
            return SortKeys.For(prefs, card.Type, card.Cost, rarity: card.Rarity, group: card.Group);
        });
        CheckOrder(hand, expected, reason);
    }

    var grouped = SampleGroups().Add(SortRule.Energy);
    Expect(grouped, "EFCADIBGH", "Energy resolves ties inside each group, with Other before Unplayable");
    var energy = grouped.Move(SortRule.Energy, 0);
    Expect(energy, "IHEFADBGC", "Secondary Keywords never moves a card across different costs");
    Expect(energy.Remove(SortRule.Keywords), "HIABDEFGC", "Omitting Keywords restores original order for cost ties");
    var all = energy.Add(SortRule.Type).Add(SortRule.Rarity).Move(SortRule.Keywords, 3)
        .Flip(SortRule.Type).Flip(SortRule.Rarity);
    Expect(all, "IHEFDGABC", "Order by cost ascending, type and rarity descending, then keyword");
    all = all.Flip(SortRule.Energy).Flip(SortRule.Rarity);
    Expect(all, "CAEFDGBIH", "Flipping two directions preserves E before F on a full tie");
    Expect(all.Remove(SortRule.Keywords), "CADEFGBIH", "Removing the fourth rule restores D before E and F");
    CheckOrder(order.Arrange(hand, null), "ABCDEFGHI", "Restore the hand after reordering and reversing multiple rules");
}

static void Descending()
{
    (string Type, int Cost, string? Rarity)[] cards =
    [
        ("Attack", 0, "Common"),
        ("Skill", 1, "Rare"),
        ("Attack", 1, "Rare"),
        ("Attack", 1, "Rare"),
        ("Power", 4, "Common"),
        ("Power", 5, "Rare"),
        ("Attack", 0, "Basic"),
        ("Modded", -1, null),
        ("Attack", 2, "Rare")
    ];
    var order = new HandOrder<char>();
    var hand = "ABCDEFGHI".ToCharArray();
    foreach (var (rule, expected) in new[]
    {
        (SortRule.Type, "EFBACDGIH"), (SortRule.Energy, "FEIBCDAGH"), (SortRule.Rarity, "BCDFIAEGH")
    })
    {
        var prefs = new SortPreferences(true, rule).Flip(rule);
        hand = order.Arrange(hand, id =>
        {
            var card = cards[id - 'A'];
            return SortKeys.For(prefs, card.Type, card.Cost, rarity: card.Rarity);
        });
        CheckOrder(hand, expected, $"Descending {rule} preserves ties and keeps unranked cards last");
    }
    CheckOrder(order.Arrange(hand, null), "ABCDEFGHI", "Restore original order after changing direction");
    (string Name, int Cost, bool X)[] energy =
        [("none", -1, false), ("X", 0, true), ("free", 0, false), ("max", int.MaxValue, false)];
    var descending = new SortPreferences(true, SortRule.Type, SortRule.Energy).Flip(SortRule.Energy);
    Check(energy.OrderBy(c => SortKeys.For(descending, "Attack", c.Cost, c.X))
        .Select(c => c.Name).SequenceEqual(["max", "free", "X", "none"]),
        "Descending secondary Energy keeps X and missing costs after all numbers.");
}

static void GroupAndRestore(SortRule rule)
{
    var order = new HandOrder<char>();
    var preferences = rule == SortRule.Keywords ? SampleGroups() : new SortPreferences(true, rule);
    OrderKey Key(char id) => id switch
    {
        'A' => SortKeys.For(preferences, "Attack", 0, rarity: "Rare"),
        'B' => SortKeys.For(preferences, "Skill", 1, rarity: "Common", group: KeywordGroup.Innate),
        'C' => SortKeys.For(preferences, "Power", 2, rarity: "Basic", group: KeywordGroup.Retain),
        'D' => SortKeys.For(preferences, "Attack", 3, rarity: "Common", group: KeywordGroup.Innate),
        'E' => SortKeys.For(preferences, "Attack", 2, rarity: "Common", group: KeywordGroup.Innate),
        _ => throw new ArgumentException(nameof(id))
    };
    var hand = order.Arrange("ABCDE".ToCharArray(), Key);
    CheckOrder(hand, rule == SortRule.Rarity ? "CBDEA" : "BDECA", $"{rule} preserves arrival order inside each group");
    CheckOrder(order.Arrange(hand, null), "ABCDE", $"Restore the hand after grouping by {rule}");
}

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
    OrderKey Type(char id) => SortKeys.For(new(true, SortRule.Type), cards[id].Type, cards[id].Cost);
    OrderKey Energy(char id) => SortKeys.For(new(true, SortRule.Energy), cards[id].Type, cards[id].Cost);
    char[] Names(char[] hand) => hand.Select(id => cards[id].Name).ToArray();

    var input = "ABC".ToCharArray();
    var hand = order.Arrange(input, Type);
    CheckOrder(hand, "BAC", "Sort the initial hand by type");
    CheckOrder(input, "ABC", "Leave the input sequence unchanged");
    hand = order.Arrange(hand, Energy);
    CheckOrder(hand, "CAB", "Switch to energy");
    CheckOrder(order.Arrange(hand, null), "ABC", "Restore the initial hand");

    hand = order.Arrange([.. hand, 'D'], Type);
    CheckOrder(hand, "BDAC", "Put the cheaper new Attack after the existing Attack in Type mode");
    hand = order.Arrange(hand, Energy);
    CheckOrder(hand, "CADB", "Keep the earlier one-cost Skill before the one-cost Attack in Energy mode");
    CheckOrder(order.Arrange(hand, null), "ABCD", "Restore the new card to the end");

    cards['B'] = ('E', "Skill", 0);
    hand = order.Arrange(hand, Type);
    CheckOrder(Names(hand), "DAEC", "Keep a transformed Skill after the earlier Skill despite its lower cost");
    hand = order.Arrange(hand, Energy);
    CheckOrder(Names(hand), "ECAD", "Use the original positions for zero-cost and one-cost ties");
    hand = order.Arrange(hand, null);
    CheckOrder(Names(hand), "AECD", "Restore E in B's slot");
    order.Clear();
    hand = order.Arrange(hand, Energy);
    CheckOrder(Names(hand), "ECAD", "Reapply the same rule");
    CheckOrder(Names(order.Arrange(hand, null)), "AECD", "A second toggle restores the same sequence");
}

static void DiscountAndRestore(SortRule rule)
{
    var order = new HandOrder<char>();
    int price = 2;
    OrderKey Cost(char id) => SortKeys.For(new(true, rule), "Attack", id == 'A' ? price : 1);
    var hand = order.Arrange(['A', 'B'], Cost);
    string expected = rule == SortRule.Energy ? "BA" : "AB";
    CheckOrder(hand, expected, $"{rule} uses cost only when sorting by Energy");
    price = 1;
    hand = order.Arrange(hand, Cost);
    CheckOrder(hand, "AB", $"{rule} restores arrival order when a discount equalizes both costs");
    price = 2;
    hand = order.Arrange(hand, Cost);
    CheckOrder(hand, expected, $"{rule} returns to the previous order when a discount expires");
    order.Clear();
    CheckOrder(order.Arrange(['B', 'A'], _ => default), "BA", "A new fight seeds from the current hand");
}

static void FullHand()
{
    var order = new HandOrder<char>();
    var hand = order.Arrange("ABCDEFGHIJ".ToCharArray(), id => (-id, 0, 0, 0));
    CheckOrder(hand, "JIHGFEDCBA", "Sort all ten slots");
    CheckOrder(order.Arrange(hand, null), "ABCDEFGHIJ", "Restore all ten slots");
    CheckOrder(order.Arrange([], _ => default), "", "Empty the hand");
    CheckOrder(order.Arrange(['J', 'A'], _ => default), "JA", "An empty layout forgets absent holders");
}

static void ReturnFromPreview()
{
    var order = new HandOrder<char>();
    static OrderKey Type(char id) => SortKeys.For(new(true, SortRule.Type), id == 'B' ? "Attack" : "Skill", 1);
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
    var hand = order.Arrange([skill, first, second], card => SortKeys.For(new(true, SortRule.Type), card.Type, 1));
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
    static OrderKey Cost(char id) => SortKeys.For(new(true, SortRule.Energy), "Skill", id switch { 'A' => 1, 'B' => 2, _ => 0 });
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
    order.Arrange(['A', 'B', 'C', 'D'], id => (-id, 0, 0, 0));
    var hand = order.Arrange(['F', 'D', 'G', 'C', 'A', 'H'], _ => default);
    CheckOrder(hand, "FAGCDH", "Drop B and insert three draws around the surviving cards");
}

static void HiddenSlots()
{
    var order = new HandOrder<char>();
    var hand = order.Arrange(['A', 'B', 'C', 'D'], id => (-id, 0, 0, 0));
    var evaluated = new List<char>();
    OrderKey Cost(char id)
    {
        evaluated.Add(id);
        return (id == 'E' ? 0 : 1, 0, 0, 0);
    }

    hand = order.Arrange([.. hand, 'E'], Cost, id => id != 'C');
    CheckOrder(hand, "ECABD", "Keep hidden C in its displayed slot when E arrives");
    Check(!evaluated.Contains('C'), "A hidden card needs no sort key.");
    CheckOrder(order.Arrange(hand, id => (id, 0, 0, 0), _ => false), "ECABD", "Keep all hidden slots fixed");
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
