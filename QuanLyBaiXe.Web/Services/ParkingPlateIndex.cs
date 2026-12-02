using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;

namespace QuanLyBaiXe.Web.Services;

public sealed class ParkingPlateIndex(IServiceScopeFactory scopes)
{
    public sealed record Snapshot(long Revision, IReadOnlySet<string> Plates);
    private sealed record CacheEntry(Snapshot Snapshot, int Generation, long RefreshAt);

    private readonly SemaphoreSlim _refresh = new(1);
    private CacheEntry? _current;
    private int _generation;

    public void Invalidate() => Interlocked.Increment(ref _generation);

    public async Task<Snapshot> GetAsync(CancellationToken cancellationToken)
    {
        var cached = Volatile.Read(ref _current);
        if (IsFresh(cached))
            return cached!.Snapshot;

        await _refresh.WaitAsync(cancellationToken);
        try
        {
            cached = _current;
            if (IsFresh(cached))
                return cached!.Snapshot;

            var generation = Volatile.Read(ref _generation);
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<QuanLyBaiXeContext>();
            var rows = await db.LuotGuiXes.AsNoTracking().Where(l => l.TrangThaiLuot == "TRONG_BAI")
                .Select(l => new { l.BienSoVao, l.BienSoRa }).ToListAsync(cancellationToken);
            var plates = rows.SelectMany(l => new[] { l.BienSoVao, l.BienSoRa })
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => Normalize(p!)).ToHashSet(StringComparer.Ordinal);
            var snapshot = cached?.Snapshot.Plates.SetEquals(plates) == true
                ? cached.Snapshot
                : new Snapshot(Math.Max(DateTime.UtcNow.Ticks, (cached?.Snapshot.Revision ?? 0) + 1), plates);
            Volatile.Write(ref _current, new CacheEntry(snapshot, generation, Environment.TickCount64 + 5000));
            return snapshot;
        }
        finally
        {
            _refresh.Release();
        }
    }

    public static string Normalize(string plate) =>
        new(plate.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private bool IsFresh(CacheEntry? entry) => entry is not null &&
        entry.Generation == Volatile.Read(ref _generation) && Environment.TickCount64 < entry.RefreshAt;
}
