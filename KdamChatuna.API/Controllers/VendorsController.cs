using System.Security.Claims;
using AutoMapper;
using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Vendors;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Repositories;
using KdamChatuna.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KdamChatuna.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
[Produces("application/json")]
public class VendorsController : ControllerBase
{
    private readonly IVendorRepository _vendors;
    private readonly IVendorService _vendorService;
    private readonly IRepository<Category> _categories;
    private readonly IMapper _mapper;

    public VendorsController(
        IVendorRepository vendors,
        IVendorService vendorService,
        IRepository<Category> categories,
        IMapper mapper)
    {
        _vendors = vendors;
        _vendorService = vendorService;
        _categories = categories;
        _mapper = mapper;
    }

    private string CurrentRole => User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

    /// <summary>
    /// רשימת בעלות מקצוע עם pagination אמיתי (Skip/Take בתוך השאילתה).
    /// טעינת Category ו-Tags נעשית בשאילתה אחת — אין N+1.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? categoryId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize is < 1 or > 50) pageSize = 10;

        var (all, total) = await _vendors.GetPagedAsync(categoryId, page, pageSize, ct);

        var items = _mapper.Map<List<VendorDto>>(all);

        return Ok(new
        {
            items,
            totalCount = total,
            page,
            pageSize,
            totalPages = (int)Math.Ceiling((double)total / pageSize)
        });
    }

    /// <summary>רשימת הקטגוריות — נדרשת לטופס "בעלת מקצוע חדשה".</summary>
    [HttpGet("categories")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCategories(CancellationToken ct)
    {
        var list = await _categories.ListAsync(null, ct);
        return Ok(list
            .OrderBy(c => c.Name)
            .Select(c => new { id = c.Id, name = c.Name })
            .ToList());
    }

    /// <summary>
    /// חשבונות Vendor שעדיין אין להם פרופיל — לשלב "שיוך לחשבון קיים".
    /// Admin בלבד.
    /// </summary>
    [HttpGet("linkable-members")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(List<LinkableMemberDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetLinkableMembers(CancellationToken ct)
    {
        var result = await _vendorService.GetLinkableMembersAsync(CurrentRole, ct);
        return result.Status switch
        {
            ResultStatus.Ok => Ok(result.Value),
            ResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>
    /// POST /api/vendors — פתיחת בעלת מקצוע חדשה (Admin בלבד).
    /// יוצר חשבון כניסה בתפקיד Vendor + פרופיל, ומחזיר את הפרופיל.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(VendorDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateVendorRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { message = "הנתונים אינם תקינים", errors = ModelState });

        var result = await _vendorService.CreateAsync(CurrentRole, request, ct);

        return result.Status switch
        {
            ResultStatus.Created => Created($"/api/vendors/{result.Value!.Id}", result.Value),
            ResultStatus.BadRequest => BadRequest(new { message = result.Error }),
            ResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = result.Error }),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            ResultStatus.Conflict => Conflict(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }
}
