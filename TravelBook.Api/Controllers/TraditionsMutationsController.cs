using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TravelBook.Api.Data;
using TravelBook.Api.Models;

namespace TravelBook.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/traditions")]
public sealed class TraditionsMutationsController(ServerDbContext db) : ControllerBase
{
    private bool TryUser(out Guid id) => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out id) && id != Guid.Empty;

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetOne(int id, CancellationToken cancellationToken)
    {
        if (!TryUser(out var userId)) return Unauthorized();
        var item = await db.Traditions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.CreatedByUserId == userId, cancellationToken);
        return item == null ? NotFound() : Ok(new { ok = true, tradition = ToResponse(item) });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateTraditionRequest request, CancellationToken cancellationToken)
    {
        if (!TryUser(out var userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Description) || string.IsNullOrWhiteSpace(request.Country))
            return BadRequest(new { ok = false, message = "Назва, опис та країна є обов’язковими." });
        var item = await db.Traditions.SingleOrDefaultAsync(x => x.Id == id && x.CreatedByUserId == userId, cancellationToken);
        if (item == null) return NotFound();
        item.Title = request.Title.Trim(); item.Description = request.Description.Trim(); item.Country = request.Country.Trim();
        item.CityOrVillage = request.CityOrVillage?.Trim() ?? ""; item.Category = string.IsNullOrWhiteSpace(request.Category) ? "Загальна" : request.Category.Trim();
        // Do not allow the text update to erase or replace existing media.
        item.UpdatedAtUtc = DateTime.UtcNow;
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { return Conflict(new { ok = false, message = "Запис було змінено або видалено." }); }
        return Ok(new { ok = true, tradition = ToResponse(item) });
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        if (!TryUser(out var userId)) return Unauthorized();
        var affected = await db.Traditions.Where(x => x.Id == id && x.CreatedByUserId == userId).ExecuteDeleteAsync(cancellationToken);
        return affected == 0 ? NotFound() : NoContent();
    }

    private static object ToResponse(Tradition x) => new { x.Id, x.Title, x.Description, x.Country, x.CityOrVillage, x.Category, x.ImageUrl, x.CreatedByUserId, x.CreatedAtUtc, x.UpdatedAtUtc };
}

public sealed class UpdateTraditionRequest
{
    [Required, StringLength(200)] public string Title { get; set; } = "";
    [Required, StringLength(5000)] public string Description { get; set; } = "";
    [Required, StringLength(150)] public string Country { get; set; } = "";
    [StringLength(150)] public string? CityOrVillage { get; set; }
    [StringLength(100)] public string? Category { get; set; }
}
