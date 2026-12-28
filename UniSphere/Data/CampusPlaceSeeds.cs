namespace UniSphere.Data;

// Plus Code centers decoded with Google's Open Location Code library, anchored to Zarqa University.
// Places without a Plus Code retain the coordinates supplied directly by the user.
// These are supplied place references, not surveyed entrances or verified walking connectors.
// Provenance, naming confidence, decoder reproduction and the rejected outlier: docs/CampusRefinementReview.md.
public static class CampusPlaceSeeds
{
    public sealed record Place(string Key, string ArabicName, string EnglishName, string Category,
        string? PlusCode, double Latitude, double Longitude);

    public static IReadOnlyList<Place> All { get; } = new Place[]
    {
        new("zu-islamic-bank", "البنك العربي الاسلامي", "Islamic International Arab Bank", "Banking", "8G4R3553+W9", 32.0598125, 36.1534375),
        new("zu-quds-hall", "مدرج القدس", "Al-Quds Hall", "Auditorium", "8G4R3564+2HP", 32.0600875, 36.156453125),
        new("zu-central-cafeteria", "كافتيريا المركزية", "Central Cafeteria", "Food", "8G4R3563+3VH", 32.0601875, 36.154734375),
        new("zu-admissions-finance", "القبول والتسجيل والمالية", "Admissions, Registration and Finance", "Administration", "8G4R3563+3VH", 32.0601875, 36.154734375),
        new("zu-economics-cafeteria", "كافتيريا الاقتصاد", "Economics Cafeteria", "Food", "8G4R3554+39W", 32.0577375, 36.155953125),
        new("zu-zarki-theater", "مدرج زاركي", "Zarki Plidium Theater", "Auditorium", "8G4R3565+43X", 32.0603625, 36.157734375),
        new("zu-sports-hall", "الصاله الرياضيه", "Sports Hall", "Sports", "8G4R3554+38M", 32.0577125, 36.155796875),
        new("zu-health-center", "المركز الصحي", "Health Center", "Health", "8G4R3563+3VH", 32.0601875, 36.154734375),
        new("zu-presidency", "رئاسة الجامعة", "University Presidency", "Administration", "8G4R3564+76Q", 32.0607125, 36.155609375),
        new("zu-student-affairs", "مبنى عمادة شؤون الطلبة", "Deanship of Student Affairs Building", "Administration", null, 32.059693, 36.154895),
        new("zu-security-safety", "مبنى الأمن والسلامة", "Security and Safety Building", "Administration", null, 32.059919, 36.153790),
        new("zu-library", "مكتبة الجامعة", "University Library", "Library", "8G4R3564+C43", 32.0610125, 36.155296875),
        new("zu-bookshop", "متجر الكتب", "BookShop", "Services", "8G4R3554+XFC", 32.0599375, 36.156140625),
        new("zu-women-prayer", "مصلى الإناث", "Women's Prayer Room", "Religious", "8G4R3554+WHQ", 32.0598375, 36.156484375),
        new("zu-men-prayer", "مصلى الذكور", "Men's Prayer Room", "Religious", "8G4R3554+WHQ", 32.0598375, 36.156484375),
        new("zu-square", "السكوير", "The Square", "Campus Landmark", "8G4R3553+JXM", 32.0590875, 36.154921875),
        new("zu-mosque", "مسجد جامعة الزرقاء", "Zarqa University Mosque", "Religious", "8G4R3552+GV9", 32.0587875, 36.152234375)
    };
}
