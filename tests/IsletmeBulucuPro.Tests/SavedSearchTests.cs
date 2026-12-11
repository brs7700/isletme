using System.IO;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class SavedSearchTests
{
    [Fact]
    public void Save_replace_delete_and_survive_corrupt_file()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "saved.json");
        try
        {
            var store = new SavedSearchStore(path);
            Assert.Empty(store.Load());
            store.Save(new SavedSearch("Kuaförler", "osm", "kuaför", "İSTANBUL", "Tuzla", "Kuaför", true, false, false));
            store.Save(new SavedSearch("Kafeler", "osm", "", "ANKARA", "", "Kafe", false, false, true));
            store.Save(new SavedSearch("kuaförler", "osm", "berber", "İSTANBUL", "Pendik", "Berber", false, false, false));
            var list = new SavedSearchStore(path).Load();
            Assert.Equal(2, list.Count);
            Assert.Equal("Pendik", list.Single(x => x.Name == "kuaförler").District);
            Assert.Single(store.Delete("KAFELER"));
            Assert.Throws<ArgumentException>(() => store.Save(new SavedSearch(" ", "osm", "", "", "", "", false, false, false)));
            File.WriteAllText(path, "{ bozuk");
            Assert.Empty(store.Load());
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
}
