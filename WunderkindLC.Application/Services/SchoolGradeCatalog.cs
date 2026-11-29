using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Abstractions;

namespace WunderkindLC.Application.Services;

/// <summary>Markaz qo'shgan sinf toifalarini o'qish (yagona joy).</summary>
public static class SchoolGradeCatalog
{
    public static Task<Dictionary<int, string>> NamesAsync(IAppDbContext db, CancellationToken ct = default) =>
        db.SchoolGradeOptions.AsNoTracking().ToDictionaryAsync(o => o.Code, o => o.Name, ct);

    public static async Task<HashSet<int>> CodesAsync(IAppDbContext db, CancellationToken ct = default) =>
        (await db.SchoolGradeOptions.AsNoTracking().Select(o => o.Code).ToListAsync(ct)).ToHashSet();
}
