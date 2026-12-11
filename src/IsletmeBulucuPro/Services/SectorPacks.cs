namespace IsletmeBulucuPro.Services;

public sealed record SectorPack(string Name, string Keyword, string Sector)
{
    public override string ToString() => Name;
}

public static class SectorPacks
{
    public static readonly IReadOnlyList<SectorPack> All =
    [
        new("Kuaför / Berber", "kuaför", "Kuaför"), new("Güzellik merkezi", "güzellik salonu", "Güzellik"),
        new("Restoran", "restoran", "Restoran"), new("Kafe", "kafe", "Kafe"),
        new("Market / Bakkal", "market", "Market"), new("Eczane", "eczane", "Eczane"),
        new("Diş kliniği", "diş hekimi", "Diş"), new("Oto servis", "oto servis", "Oto servis"),
        new("Çiçekçi", "çiçekçi", "Çiçekçi"), new("Spor salonu", "spor salonu", "Spor"),
        new("Emlak ofisi", "emlak", "Emlak"), new("Temizlik", "temizlik şirketi", "Temizlik")
    ];
}
