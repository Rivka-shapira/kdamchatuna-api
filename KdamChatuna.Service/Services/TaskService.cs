using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs;
using KdamChatuna.Core.DTOs.Tasks;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Services;
using TaskStatus = KdamChatuna.Core.Enums.TaskStatus;
namespace KdamChatuna.Service.Services;

public class TaskService : ITaskService
{
    private readonly IRepository<BrideTask> _tasks;
    private readonly IRepository<Wedding> _weddings;

    public TaskService(IRepository<BrideTask> tasks, IRepository<Wedding> weddings)
    {
        _tasks = tasks;
        _weddings = weddings;
    }

    public async Task<Result<PagedResult<TaskDto>>> GetPagedAsync(
        int brideId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize is < 1 or > 50) pageSize = 10;

        var wedding = await _weddings.FirstOrDefaultAsync(w => w.BrideId == brideId, ct);
        if (wedding is null)
            return Result<PagedResult<TaskDto>>.NotFound("לא נמצאה חתונה למשתמשת");

        var all = await _tasks.ListAsync(t => t.WeddingId == wedding.Id, ct);

        IEnumerable<BrideTask> filtered = all;
        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<TaskStatus>(status, true, out var st))
            filtered = all.Where(t => t.Status == st);

        var list = filtered.OrderBy(t => t.DueDate).ToList();
        var total = list.Count;

        var items = list
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(Map)
            .ToList();

        return Result<PagedResult<TaskDto>>.Ok(new PagedResult<TaskDto>
        {
            Items = items,
            TotalCount = total,
            Page = page,
            PageSize = pageSize
        });
    }
    
    public async Task<Result<TaskDto>> CreateAsync(
        CreateTaskRequest request, int brideId, CancellationToken ct = default)
    {
        var wedding = await _weddings.FirstOrDefaultAsync(w => w.BrideId == brideId, ct);
        if (wedding is null)
            return Result<TaskDto>.NotFound("לא נמצאה חתונה למשתמשת");

        if (request.DueDate > wedding.WeddingDate)
            return Result<TaskDto>.BadRequest("תאריך היעד חייב להיות לפני תאריך החתונה");

        var task = new BrideTask
        {
            PreferredHour = request.PreferredHour,
            WeddingId = wedding.Id,
            Title = request.Title.Trim(),
            EstimatedHours = request.EstimatedHours,
            DueDate = request.DueDate,
            PreferredPartOfDay = (PartOfDay)request.PreferredPartOfDay,
            Status = TaskStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _tasks.AddAsync(task, ct);
        await _tasks.SaveChangesAsync(ct);

        return Result<TaskDto>.Ok(Map(task));
    }

    public async Task<Result<TaskDto>> UpdateStatusAsync(
        int taskId, int brideId, int newStatus, CancellationToken ct = default)
    {
        var task = await _tasks.GetByIdAsync(taskId, ct);
        if (task is null)
            return Result<TaskDto>.NotFound("המשימה לא נמצאה");

        var wedding = await _weddings.FirstOrDefaultAsync(w => w.BrideId == brideId, ct);
        if (wedding is null || task.WeddingId != wedding.Id)
            return Result<TaskDto>.Forbidden("אין לך הרשאה לעדכן משימה זו");

        if (!Enum.IsDefined(typeof(TaskStatus), newStatus))
            return Result<TaskDto>.BadRequest("סטטוס לא חוקי");

        task.Status = (TaskStatus)newStatus;
        await _tasks.SaveChangesAsync(ct);

        return Result<TaskDto>.Ok(Map(task));
    }

    private static TaskDto Map(BrideTask t) => new()
    {
        PreferredHour = t.PreferredHour,
        Id = t.Id,
        Title = t.Title,
        EstimatedHours = t.EstimatedHours,
        DueDate = t.DueDate,
        PreferredPartOfDay = t.PreferredPartOfDay.ToString(),
        Status = t.Status.ToString()
    };
}