using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs;
using KdamChatuna.Core.DTOs.Tasks;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Repositories;
using KdamChatuna.Core.Interfaces.Services;
using TaskStatus = KdamChatuna.Core.Enums.TaskStatus;
namespace KdamChatuna.Service.Services;

public class TaskService : ITaskService
{
    private readonly ITaskRepository _tasks;
    private readonly IRepository<Wedding> _weddings;
    private readonly AutoMapper.IMapper _mapper;

    public TaskService(ITaskRepository tasks, IRepository<Wedding> weddings, AutoMapper.IMapper mapper)
    {
        _tasks = tasks;
        _weddings = weddings;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<TaskDto>>> GetPagedAsync(
        int brideId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize is < 1 or > 50) pageSize = 10;

        var wedding = await _weddings.FirstOrDefaultAsync(w => w.BrideId == brideId, ct);
        if (wedding is null)
            return Result<PagedResult<TaskDto>>.NotFound("לא נמצאה חתונה למשתמשת");

        // Skip/Take מתבצעים בתוך השאילתה — לא בזיכרון.
        var (items, total) = await _tasks.GetPagedAsync(brideId, status, page, pageSize, ct);

        return Result<PagedResult<TaskDto>>.Ok(new PagedResult<TaskDto>
        {
            Items = _mapper.Map<List<TaskDto>>(items),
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

        return Result<TaskDto>.Ok(_mapper.Map<TaskDto>(task));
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
        _tasks.Update(task);
        await _tasks.SaveChangesAsync(ct);

        return Result<TaskDto>.Ok(_mapper.Map<TaskDto>(task));
    }
}