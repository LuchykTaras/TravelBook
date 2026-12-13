using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TravelBook.Api.Data;
using TravelBook.Api.Models;

namespace TravelBook.Api.Controllers
{
    [ApiController]
    [Route("api/traditions")]
    [Authorize]
    public sealed class TraditionsController : ControllerBase
    {
        private readonly ServerDbContext _dbContext;

        private readonly ILogger<TraditionsController> _logger;


        public TraditionsController(
            ServerDbContext dbContext,
            ILogger<TraditionsController> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }


        // =====================================================
        // GET /api/traditions
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var userIdValue =
                User.FindFirst(
                    ClaimTypes.NameIdentifier)
                    ?.Value;


            if (!Guid.TryParse(
                userIdValue,
                out var userId))
            {
                return Unauthorized(new
                {
                    ok = false,

                    message =
                        "JWT не містить коректного userId."
                });
            }


            try
            {
                var traditions =
                    await _dbContext.Traditions
                        .AsNoTracking()
                        .Where(
                            x =>
                                x.CreatedByUserId ==
                                userId)
                        .OrderByDescending(
                            x => x.Id)
                        .Select(
                            x => new
                            {
                                x.Id,
                                x.Title,
                                x.Description,
                                x.Country,
                                x.CityOrVillage,
                                x.Category,
                                x.ImageUrl
                            })
                        .ToListAsync();


                return Ok(new
                {
                    ok = true,

                    userId,

                    count =
                        traditions.Count,

                    traditions
                });
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Failed to load traditions for user {UserId}.",
                    userId);


                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        ok = false,

                        message =
                            "Не вдалося завантажити традиції."
                    });
            }
        }


        // =====================================================
        // POST /api/traditions
        // =====================================================

        [HttpPost]
        public async Task<IActionResult> CreateTradition(
            [FromBody] CreateTraditionRequest request)
        {
            var userIdValue =
                User.FindFirst(
                    ClaimTypes.NameIdentifier)
                    ?.Value;


            if (!Guid.TryParse(
                userIdValue,
                out var userId))
            {
                return Unauthorized(new
                {
                    ok = false,

                    message =
                        "JWT не містить коректного userId."
                });
            }


            if (string.IsNullOrWhiteSpace(
                request.Title))
            {
                return BadRequest(new
                {
                    ok = false,

                    message =
                        "Назву традиції не передано."
                });
            }


            if (string.IsNullOrWhiteSpace(
                request.Description))
            {
                return BadRequest(new
                {
                    ok = false,

                    message =
                        "Опис традиції не передано."
                });
            }


            if (string.IsNullOrWhiteSpace(
                request.Country))
            {
                return BadRequest(new
                {
                    ok = false,

                    message =
                        "Країну не передано."
                });
            }


            try
            {
                var user =
                    await _dbContext.Users
                        .SingleOrDefaultAsync(
                            x => x.Id == userId);


                if (user == null)
                {
                    return Unauthorized(new
                    {
                        ok = false,

                        message =
                            "Користувача не знайдено."
                    });
                }


                var tradition =
                    new Tradition
                    {
                        Title =
                            request.Title.Trim(),

                        Description =
                            request.Description.Trim(),

                        Country =
                            request.Country.Trim(),

                        CityOrVillage =
                            request.CityOrVillage?.Trim()
                            ?? string.Empty,

                        Category =
                            string.IsNullOrWhiteSpace(
                                request.Category)
                                ? "Загальна"
                                : request.Category.Trim(),

                        ImageUrl =
                            string.IsNullOrWhiteSpace(
                                request.ImageUrl)
                                ? null
                                : request.ImageUrl.Trim(),

                        CreatedByUserId =
                            userId
                    };


                _dbContext.Traditions.Add(
                    tradition);


                await _dbContext
                    .SaveChangesAsync();


                return Created(
                    $"/api/traditions/{tradition.Id}",
                    new
                    {
                        ok = true,

                        tradition = new
                        {
                            tradition.Id,
                            tradition.Title,
                            tradition.Description,
                            tradition.Country,
                            tradition.CityOrVillage,
                            tradition.Category,
                            tradition.ImageUrl,
                            tradition.CreatedByUserId
                        }
                    });
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Failed to create tradition for user {UserId}.",
                    userId);


                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        ok = false,

                        message =
                            "Не вдалося створити традицію."
                    });
            }
        }
    }


    // =========================================================
    // DTO: CREATE TRADITION
    // =========================================================

    public sealed class CreateTraditionRequest
    {
        public string Title { get; set; } =
            string.Empty;

        public string Description { get; set; } =
            string.Empty;

        public string Country { get; set; } =
            string.Empty;

        public string? CityOrVillage
        {
            get;
            set;
        }

        public string? Category
        {
            get;
            set;
        }

        public string? ImageUrl
        {
            get;
            set;
        }
    }
}