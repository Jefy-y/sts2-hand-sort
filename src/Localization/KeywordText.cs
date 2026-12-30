using MegaCrit.Sts2.Core.Localization;

namespace HandSort;

internal sealed record KeywordText(string CompactName, string Title, string Other, string Others,
    string Done, string Back, string Add, string Remove, string Move, Func<int, string> FormatCount)
{
    private static readonly KeywordText English = new("Keywords", "Keyword order", "Other cards", "Others",
        "Done", "Back", "Add", "Remove", "Move", n => n == 1 ? "1 card" : $"{n} cards");

    private static readonly KeywordText Spanish = new("Palabras\nclave", "Orden de palabras clave", "Otras cartas", "Otras",
        "Listo", "Volver", "Añadir", "Quitar", "Mover", n => n == 1 ? "1 carta" : $"{n} cartas");

    private static readonly Dictionary<string, KeywordText> Translations = new()
    {
        ["ara"] = new("الكلمات\nالمفتاحية", "ترتيب الكلمات المفتاحية", "بطاقات أخرى", "أخرى",
            "تم", "رجوع", "إضافة", "إزالة", "نقل", n => $"البطاقات: {n}"),
        ["deu"] = new("Schlüssel-\nwörter", "Reihenfolge der Schlüsselwörter", "Andere Karten", "Andere",
            "Fertig", "Zurück", "Hinzufügen", "Entfernen", "Verschieben", n => n == 1 ? "1 Karte" : $"{n} Karten"),
        ["esp"] = Spanish with { Add = "Agregar" },
        ["fra"] = new("Mots-clés", "Ordre des mots-clés", "Autres cartes", "Autres",
            "Terminé", "Retour", "Ajouter", "Retirer", "Déplacer", n => n <= 1 ? $"{n} carte" : $"{n} cartes"),
        ["ind"] = new("Kata kunci", "Urutan kata kunci", "Kartu lain", "Lainnya",
            "Selesai", "Kembali", "Tambah", "Hapus", "Pindahkan", n => $"{n} kartu"),
        ["ita"] = new("Parole\nchiave", "Ordine delle parole chiave", "Altre carte", "Altre",
            "Fatto", "Indietro", "Aggiungi", "Rimuovi", "Sposta", n => n == 1 ? "1 carta" : $"{n} carte"),
        ["jpn"] = new("キーワード", "キーワードの順序", "その他のカード", "その他",
            "完了", "戻る", "追加", "削除", "移動", n => $"{n}枚"),
        ["kor"] = new("키워드", "키워드 순서", "기타 카드", "기타",
            "완료", "뒤로", "추가", "제거", "이동", n => $"{n}장"),
        ["pol"] = new("Słowa\nkluczowe", "Kolejność słów kluczowych", "Inne karty", "Inne",
            "Gotowe", "Wstecz", "Dodaj", "Usuń", "Przenieś", PolishCount),
        ["ptb"] = new("Palavras-\nchave", "Ordem das palavras-chave", "Outras cartas", "Outras",
            "Pronto", "Voltar", "Adicionar", "Remover", "Mover", n => n == 1 ? "1 carta" : $"{n} cartas"),
        ["rus"] = new("Ключевые\nслова", "Порядок ключевых слов", "Другие карты", "Другие",
            "Готово", "Назад", "Добавить", "Убрать", "Переместить", RussianCount),
        ["spa"] = Spanish,
        ["tha"] = new("คำสำคัญ", "ลำดับคำสำคัญ", "การ์ดอื่น ๆ", "อื่น ๆ",
            "เสร็จสิ้น", "กลับ", "เพิ่ม", "นำออก", "ย้าย", n => $"{n} ใบ"),
        ["tur"] = new("Anahtar\nkelimeler", "Anahtar kelime sırası", "Diğer kartlar", "Diğerleri",
            "Bitti", "Geri", "Ekle", "Kaldır", "Taşı", n => $"{n} kart"),
        ["zhs"] = new("关键词", "关键词顺序", "其他卡牌", "其他",
            "完成", "返回", "添加", "移除", "移动", n => $"{n} 张牌"),
        ["zht"] = new("關鍵字", "關鍵字順序", "其他卡牌", "其他",
            "完成", "返回", "新增", "移除", "移動", n => $"{n} 張牌")
    };

    internal static KeywordText For(string? language) =>
        language != null && Translations.TryGetValue(language, out var text) ? text : English;

    internal string Count(int n) => FormatCount(n);

    private static string PolishCount(int n) => (n % 100, n % 10) switch
    {
        _ when n == 1 => "1 karta",
        ( >= 12 and <= 14, _) => $"{n} kart",
        (_, >= 2 and <= 4) => $"{n} karty",
        _ => $"{n} kart"
    };

    private static string RussianCount(int n) => (n % 100, n % 10) switch
    {
        ( >= 11 and <= 14, _) => $"{n} карт",
        (_, 1) => $"{n} карта",
        (_, >= 2 and <= 4) => $"{n} карты",
        _ => $"{n} карт"
    };

    internal string Name(KeywordGroup group, bool compact = false)
    {
        if (group == KeywordGroup.Other) return compact ? Others : Other;
        return KeywordName(group.ToString());
    }

    private static string KeywordName(string keyword)
    {
        if (LocManager.Instance == null) return keyword;
        var title = LocString.GetIfExists("card_keywords", $"{keyword.ToUpperInvariant()}.title");
        return title?.GetFormattedText() ?? keyword;
    }
}
