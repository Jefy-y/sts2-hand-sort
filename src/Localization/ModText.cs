using MegaCrit.Sts2.Core.Localization;

namespace HandSort;

internal sealed record ModText(
    string Loaded, string SortOff, string SortOn, string Type, string Energy, string Rarity,
    string SortBy, string CardType, string EnergyCost, string KeywordGroups, string Ascending, string Descending,
    string BlockWhileSorting, string Close)
{
    private static readonly ModText English = new(
        "Loaded.", "Sort off", "Sort on", "Type", "Energy", "Rarity",
        "Sort by", "Card type", "Energy cost", "Keywords", "Ascending", "Descending",
        "Block play while sorting", "Close");

    private static readonly ModText Spanish = new(
        "Cargado.", "Sin ordenar", "Ordenada", "Tipo", "Energía", "Rareza",
        "Ordenar por", "Tipo de carta", "Coste de energía", "Palabras clave", "Ascendente", "Descendente",
        "Bloquear jugadas al ordenar", "Cerrar");

    private static readonly Dictionary<string, ModText> Translations = new()
    {
        ["ara"] = new("تم التحميل.", "الفرز متوقف", "الفرز مفعّل", "النوع", "الطاقة", "الندرة",
            "فرز حسب", "نوع البطاقة", "تكلفة الطاقة", "الكلمات المفتاحية", "تصاعدي", "تنازلي",
            "منع لعب البطاقات أثناء الفرز", "إغلاق"),
        ["deu"] = new("Geladen.", "Unsortiert", "Sortiert", "Typ", "Energie", "Seltenheit",
            "Sortieren nach", "Kartentyp", "Energiekosten", "Schlüsselwörter", "Aufsteigend", "Absteigend",
            "Ausspielen beim Sortieren sperren", "Schließen"),
        ["esp"] = Spanish with { EnergyCost = "Costo de energía" },
        ["fra"] = new("Chargé.", "Tri inactif", "Tri actif", "Type", "Énergie", "Rareté",
            "Trier par", "Type de carte", "Coût en énergie", "Mots-clés", "Croissant", "Décroissant",
            "Bloquer les cartes pendant le tri", "Fermer"),
        ["ind"] = new("Berhasil dimuat.", "Urutan asli", "Terurut", "Tipe", "Energi", "Kelangkaan",
            "Urutkan menurut", "Tipe kartu", "Biaya energi", "Kata kunci", "Menaik", "Menurun",
            "Cegah kartu dimainkan saat diurutkan", "Tutup"),
        ["ita"] = new("Caricato.", "Originale", "Ordinata", "Tipo", "Energia", "Rarità",
            "Ordina per", "Tipo di carta", "Costo in energia", "Parole chiave", "Crescente", "Decrescente",
            "Blocca le giocate durante il riordino", "Chiudi"),
        ["jpn"] = new("読み込みました。", "並べ替えオフ", "並べ替えオン", "タイプ", "コスト", "レア度",
            "並べ替え基準", "カードタイプ", "エナジーコスト", "キーワード", "昇順", "降順",
            "並べ替え中はカードの使用を禁止", "閉じる"),
        ["kor"] = new("불러왔습니다.", "정렬 꺼짐", "정렬 켜짐", "유형", "에너지", "희귀도",
            "정렬 기준", "카드 유형", "에너지 비용", "키워드", "오름차순", "내림차순",
            "정렬 중 카드 사용 차단", "닫기"),
        ["pol"] = new("Załadowano.", "Sort. wył.", "Sort. wł.", "Typ", "Energia", "Rzadkość",
            "Sortuj według", "Typ karty", "Koszt energii", "Słowa kluczowe", "Rosnąco", "Malejąco",
            "Blokuj zagrywanie podczas sortowania", "Zamknij"),
        ["ptb"] = new("Carregado.", "Original", "Ordenada", "Tipo", "Energia", "Raridade",
            "Ordenar por", "Tipo de carta", "Custo de energia", "Palavras-chave", "Crescente", "Decrescente",
            "Bloquear jogadas ao ordenar", "Fechar"),
        ["rus"] = new("Загружено.", "Сорт. выкл.", "Сорт. вкл.", "Тип", "Энергия", "Редкость",
            "Сортировка", "Тип карты", "Затраты энергии", "Ключевые слова", "По возрастанию", "По убыванию",
            "Запретить розыгрыш при сортировке", "Закрыть"),
        ["spa"] = Spanish,
        ["tha"] = new("โหลดแล้ว", "เรียง ปิด", "เรียง เปิด", "ประเภท", "พลังงาน", "ความหายาก",
            "เรียงตาม", "ประเภทการ์ด", "ค่าพลังงาน", "คำสำคัญ", "น้อยไปมาก", "มากไปน้อย",
            "ห้ามเล่นการ์ดขณะเรียง", "ปิด"),
        ["tur"] = new("Yüklendi.", "Sırasız", "Sıralı", "Tür", "Enerji", "Nadirlik",
            "Sıralama ölçütü", "Kart türü", "Enerji bedeli", "Anahtar kelimeler", "Artan", "Azalan",
            "Sıralarken kart oynamayı engelle", "Kapat"),
        ["zhs"] = new("已加载。", "排序关闭", "排序开启", "类型", "耗能", "稀有度",
            "排序方式", "卡牌类型", "当前耗能", "关键词", "升序", "降序",
            "排序时禁止出牌", "关闭"),
        ["zht"] = new("已載入。", "排序關閉", "排序開啟", "類型", "耗能", "稀有度",
            "排序方式", "卡牌類型", "目前耗能", "關鍵字", "遞增", "遞減",
            "排序時禁止出牌", "關閉")
    };

    internal static ModText Current => For(LocManager.Instance?.Language);

    internal string CompactName(SortRule rule, KeywordText keywords) => rule switch
    {
        SortRule.Type => Type,
        SortRule.Energy => Energy,
        SortRule.Rarity => Rarity,
        SortRule.Keywords => keywords.CompactName,
        _ => throw new ArgumentOutOfRangeException(nameof(rule))
    };

    internal string RuleName(SortRule rule) => rule switch
    {
        SortRule.Type => CardType,
        SortRule.Energy => EnergyCost,
        SortRule.Rarity => Rarity,
        SortRule.Keywords => KeywordGroups,
        _ => throw new ArgumentOutOfRangeException(nameof(rule))
    };

    internal static ModText For(string? language) =>
        language != null && Translations.TryGetValue(language, out var text) ? text : English;
}
