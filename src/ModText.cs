using MegaCrit.Sts2.Core.Localization;

namespace HandSort;

internal sealed record ModText(
    string Loaded, string SortOff, string SortOn, string Type, string Energy,
    string SortTip, string RestoreTip, string RuleTip)
{
    private static readonly ModText English = new(
        "Loaded.", "Sort off", "Sort on", "Type", "Energy",
        "Sort your hand.", "Restore the original hand order.", "Sort by card type or current energy cost.");

    private static readonly ModText Spanish = new(
        "Cargado.", "Sin ordenar", "Ordenada", "Tipo", "Energía",
        "Ordena tu mano.", "Recupera el orden original de tu mano.", "Ordena por tipo de carta o coste de energía actual.");

    private static readonly Dictionary<string, ModText> Translations = new()
    {
        ["ara"] = new("تم التحميل.", "الفرز متوقف", "الفرز مفعّل", "النوع", "الطاقة",
            "افرز بطاقات يدك.", "استعد الترتيب الأصلي لبطاقات يدك.", "افرز حسب نوع البطاقة أو كلفة الطاقة الحالية."),
        ["deu"] = new("Geladen.", "Unsortiert", "Sortiert", "Typ", "Energie",
            "Sortiere deine Hand.", "Stelle die ursprüngliche Reihenfolge wieder her.", "Nach Kartentyp oder aktuellen Energiekosten sortieren."),
        ["esp"] = Spanish with { RuleTip = "Ordena por tipo de carta o costo de energía actual." },
        ["fra"] = new("Chargé.", "Tri inactif", "Tri actif", "Type", "Énergie",
            "Triez votre main.", "Rétablissez l’ordre initial de votre main.", "Triez par type de carte ou par coût actuel en énergie."),
        ["ind"] = new("Berhasil dimuat.", "Urutan asli", "Terurut", "Tipe", "Energi",
            "Urutkan kartu di tangan.", "Kembalikan urutan awal kartu di tangan.", "Urutkan menurut tipe kartu atau biaya energi saat ini."),
        ["ita"] = new("Caricato.", "Originale", "Ordinata", "Tipo", "Energia",
            "Ordina la mano.", "Ripristina l’ordine originale della mano.", "Ordina per tipo di carta o costo attuale in energia."),
        ["jpn"] = new("読み込みました。", "並べ替えオフ", "並べ替えオン", "タイプ", "コスト",
            "手札を並べ替えます。", "手札を元の順番に戻します。", "カードのタイプか現在のエナジーコストで並べ替えます。"),
        ["kor"] = new("불러왔습니다.", "정렬 꺼짐", "정렬 켜짐", "유형", "에너지",
            "손에 있는 카드를 정렬합니다.", "손에 있는 카드를 원래 순서로 되돌립니다.", "카드 유형 또는 현재 에너지 비용으로 정렬합니다."),
        ["pol"] = new("Załadowano.", "Sort. wył.", "Sort. wł.", "Typ", "Energia",
            "Posortuj karty w ręce.", "Przywróć pierwotną kolejność kart.", "Sortuj według typu karty lub aktualnego kosztu energii."),
        ["ptb"] = new("Carregado.", "Original", "Ordenada", "Tipo", "Energia",
            "Ordene sua mão.", "Restaure a ordem original da mão.", "Ordene por tipo de carta ou custo atual de energia."),
        ["rus"] = new("Загружено.", "Сорт. выкл.", "Сорт. вкл.", "Тип", "Энергия",
            "Отсортировать карты в руке.", "Вернуть исходный порядок карт в руке.", "Сортировать по типу карты или текущей стоимости в энергии."),
        ["spa"] = Spanish,
        ["tha"] = new("โหลดแล้ว", "เรียง ปิด", "เรียง เปิด", "ประเภท", "พลังงาน",
            "เรียงการ์ดในมือ", "คืนลำดับเดิมของการ์ดในมือ", "เรียงตามประเภทการ์ดหรือค่าร่ายปัจจุบัน"),
        ["tur"] = new("Yüklendi.", "Sırasız", "Sıralı", "Tür", "Enerji",
            "Elini sırala.", "Eldeki kartları ilk sırasına döndür.", "Kart türüne veya mevcut enerji bedeline göre sırala."),
        ["zhs"] = new("已加载。", "排序关闭", "排序开启", "类型", "耗能",
            "整理手牌。", "恢复手牌的原始顺序。", "按卡牌类型或当前耗能排序。"),
        ["zht"] = new("已載入。", "排序關閉", "排序開啟", "類型", "耗能",
            "整理手牌。", "還原手牌的原始順序。", "依卡牌類型或目前耗能排序。")
    };

    internal static ModText Current => For(LocManager.Instance?.Language);

    internal static ModText For(string? language) =>
        language != null && Translations.TryGetValue(language, out var text) ? text : English;
}
