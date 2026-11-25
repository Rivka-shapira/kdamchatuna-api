using AutoMapper;
using KdamChatuna.Core.DTOs.Vendors;
using KdamChatuna.Core.Interfaces.Repositories;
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
    private readonly IMapper _mapper;

    public VendorsController(IVendorRepository vendors, IMapper mapper)
    {
        _vendors = vendors;
        _mapper = mapper;
    }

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
}
