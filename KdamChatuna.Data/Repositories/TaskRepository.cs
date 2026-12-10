using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;
using TaskStatus = KdamChatuna.Core.Enums.TaskStatus;

namespace KdamChatuna.Data.Repositories;

public class TaskRepository : Repository<BrideTask>, ITaskRepository
{
    public TaskRepository(AppDbContext context) : base(context) { }

    /// <summary>
    /// Pagination אמיתי — Skip/Take בתוך השאילתה, לא ToList ואז חיתוך.
    /// AsNoTracking כי זו קריאה בלבד. TotalCount = COUNT נפרד על אותו Where.
    /// </summary>
    public async Task<(List<BrideTask> Items, int Total)> GetPagedAsync(
        int brideId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize is < 1 or > 50) pageSize = 10;

        var query = _set
            .AsNoTracking()
            .Where(t => t.Wedding.BrideId == brideId);

        if (!string.IsNullOrWhiteSpace(status)
            && Enum.TryParse<TaskStatus>(status, true, out var st))
        {
            query = query.Where(t => t.Status == st);
        }

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderBy(t => t.DueDate)
            .ThenBy(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<List<BrideTask>> GetForCalendarAsync(
        int brideId, DateOnly? from, DateOnly? to, IReadOnlyCollection<TaskStatus>? statuses,
        CancellationToken ct = default)
    {
        var query = _set
            .AsNoTracking()
            .Where(t => t.Wedding.BrideId == brideId);

        if (from.HasValue)
            query = query.Where(t => t.DueDate >= from.Value);

        if (to.HasValue)
            query = query.Where(t => t.DueDate <= to.Value);

        if (statuses is { Count: > 0 })
        {
            // Contains על enum מתורגם ל-IN(...) ב-SQL — לא נשלף הכל לזיכרון
            var list = statuses.ToList();
            query = query.Where(t => list.Contains(t.Status));
        }

        return await query
            .OrderBy(t => t.DueDate)
            .ThenBy(t => t.Id)
            .ToListAsync(ct);
    }

    public async Task<List<BrideTask>> GetByDueDateAsync(
        int brideId, DateOnly dueDate, CancellationToken ct = default)
    {
        // משימה מבוטלת פנויה את הזמן שלה — ולכן לא חוסמת יצירת משימה חדשה.
        return await _set
            .AsNoTracking()
            .Where(t => t.Wedding.BrideId == brideId
                        && t.DueDate == dueDate
                        && t.Status != TaskStatus.Cancelled)
            .OrderBy(t => t.Id)
            .ToListAsync(ct);
    }
}
