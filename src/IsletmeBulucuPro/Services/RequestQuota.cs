using System.IO;
using System.Text.Json;

namespace IsletmeBulucuPro.Services;

public sealed class RequestQuota(string path, TimeProvider? clock = null)
{
    private readonly object _gate = new();
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    public void Reserve()
    {
        lock (_gate)
        {
            var now = _clock.GetLocalNow();
            var state = File.Exists(path) ? JsonSerializer.Deserialize<QuotaState>(File.ReadAllText(path)) ?? new() : new QuotaState();
            var day = now.ToString("yyyy-MM-dd");
            var month = now.ToString("yyyy-MM");
            if (state.Day != day) { state.Day = day; state.Daily = 0; }
            if (state.Month != month) { state.Month = month; state.Monthly = 0; }
            if (state.Daily >= 30 || state.Monthly >= 900) throw new InvalidOperationException("Günlük veya aylık API sınırına ulaşıldı.");
            state.Daily++; state.Monthly++;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(state));
            File.Move(temporary, path, true);
        }
    }
    private sealed class QuotaState
    {
        public string Day { get; set; } = "";
        public string Month { get; set; } = "";
        public int Daily { get; set; }
        public int Monthly { get; set; }
    }
}
