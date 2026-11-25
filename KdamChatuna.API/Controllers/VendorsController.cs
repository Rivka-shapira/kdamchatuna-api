using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KdamChatuna.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class VendorsController : ControllerBase
{
    private readonly IRepository<Vendor> _vendors;

    public VendorsController(IRepository<Vendor> vendors) => _vendors = vendors;

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? categoryId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize is < 1 or > 50) pageSize = 10;

        var all = await _vendors.ListAsync(
            categoryId.HasValue ? v => v.CategoryId == categoryId.Value : null, ct);

        var total = all.Count;
        var items = all
            .OrderBy(v => v.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(v => new { v.Id, v.Name, v.Phone, v.Address, v.CategoryId })
            .ToList();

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