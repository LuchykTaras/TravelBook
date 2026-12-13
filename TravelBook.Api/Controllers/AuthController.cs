using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TravelBook.Api.Data;
using TravelBook.Api.Models;
using TravelBook.Api.Services;

namespace TravelBook.Api.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public sealed class AuthController : ControllerBase
    {
        private readonly OtpService _otpService;
        private readonly ResendEmailService _emailService;
        private readonly RefreshTokenService _refreshTokenService;
        private readonly JwtTokenService _jwtTokenService;
        private readonly ServerDbContext _dbContext;
        private readonly ILogger<AuthController> _logger;

        public AuthController(
    OtpService otpService,
    ResendEmailService emailService,
    RefreshTokenService refreshTokenService,
    JwtTokenService jwtTokenService,
    ServerDbContext dbContext,
    ILogger<AuthController> logger)
        {
            _otpService = otpService;
            _emailService = emailService;
            _refreshTokenService = refreshTokenService;
            _jwtTokenService = jwtTokenService;
            _dbContext = dbContext;
            _logger = logger;
        }

        // POST:
        // /api/auth/request-code
        [HttpPost("request-code")]
        public async Task<IActionResult> RequestCode(
            [FromBody] RequestCodeRequest request)
        {
            var email = OtpService.NormalizeEmail(request.Email);

            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(new
                {
                    ok = false,
                    message = "Введіть коректну email-адресу."
                });
            }

            if (!OtpService.IsBestEmail(email))
            {
                return BadRequest(new
                {
                    ok = false,
                    message =
                        "Доступ до розділу «Традиції» дозволено лише для пошти @best-eu.org."
                });
            }

            try
            {
                // 1. Генеруємо OTP.
                // У БД зберігається тільки hash.
                var code =
                    await _otpService.CreateOtpAsync(email);

                // 2. Надсилаємо реальний код через Resend.
                await _emailService.SendOtpAsync(
                    email,
                    code);

                return Ok(new
                {
                    ok = true,
                    email,
                    expiresInSeconds = 600,
                    message =
                        "Код підтвердження надіслано на BEST-пошту."
                });
            }
            catch (InvalidOperationException exception)
            {
                _logger.LogWarning(
                    exception,
                    "OTP request rejected for {Email}.",
                    email);

                return BadRequest(new
                {
                    ok = false,
                    message = exception.Message
                });
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Failed to send OTP to {Email}.",
                    email);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        ok = false,
                        message =
                            "Не вдалося надіслати код підтвердження."
                    });
            }
        }


        // POST:
        // /api/auth/verify-code
        [HttpPost("verify-code")]
        public async Task<IActionResult> VerifyCode(
            [FromBody] VerifyCodeRequest request)
        {
            var email =
                OtpService.NormalizeEmail(request.Email);

            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(new
                {
                    ok = false,
                    message =
                        "Введіть коректну email-адресу."
                });
            }

            if (!OtpService.IsBestEmail(email))
            {
                return BadRequest(new
                {
                    ok = false,
                    message =
                        "Доступ до розділу «Традиції» дозволено лише для пошти @best-eu.org."
                });
            }

            if (string.IsNullOrWhiteSpace(request.Code))
            {
                return BadRequest(new
                {
                    ok = false,
                    message =
                        "Введіть код підтвердження."
                });
            }

            var code =
                request.Code.Trim();

            if (code.Length != 6 ||
                !code.All(char.IsDigit))
            {
                return BadRequest(new
                {
                    ok = false,
                    message =
                        "Код підтвердження повинен містити 6 цифр."
                });
            }

            try
            {
                var verified =
                    await _otpService.VerifyOtpAsync(
                        email,
                        code);

                if (!verified)
                {
                    return BadRequest(new
                    {
                        ok = false,
                        message =
                            "Код неправильний, прострочений або вже використаний."
                    });
                }


                // Поточний момент входу.
                var now =
                    DateTime.UtcNow;


                // Шукаємо користувача за нормалізованим email.
                var user =
                    await _dbContext.Users
                        .SingleOrDefaultAsync(
                            x => x.Email == email);


                // Запам'ятовуємо, чи створили нового користувача.
                var userCreated =
                    false;


                if (user == null)
                {
                    // Перший успішний вхід цього BEST-користувача.
                    user =
                        new ApiUser
                        {
                            Email = email,
                            CreatedAtUtc = now,
                            LastLoginAtUtc = now
                        };

                    _dbContext.Users.Add(user);

                    userCreated =
                        true;
                }
                else
                {
                    // Користувач уже існує.
                    // Оновлюємо тільки час останнього успішного входу.
                    user.LastLoginAtUtc =
                        now;
                }


                await _dbContext.SaveChangesAsync();

                // =====================================================
                // REFRESH TOKEN
                // =====================================================

                /*
                 * RAW refresh token.
                 *
                 * Саме це значення ми один раз
                 * повернемо клієнту.
                 *
                 * У SQLite RAW token НЕ записується.
                 */
                var refreshToken =
                    _refreshTokenService.CreateToken();


                /*
                 * У БД зберігаємо лише SHA-256 hash.
                 */
                var refreshTokenHash =
                    _refreshTokenService.HashToken(
                        refreshToken);


                /*
                 * Сесія живе 30 днів.
                 */
                var refreshTokenExpiresAtUtc =
                    now.AddDays(30);


                /*
                 * Назва пристрою.
                 */
                var deviceName =
                    string.IsNullOrWhiteSpace(
                        request.DeviceName)
                        ? "Unknown device"
                        : request.DeviceName.Trim();


                var refreshSession =
                    new RefreshSession
                    {
                        UserId =
                            user.Id,

                        TokenHash =
                            refreshTokenHash,

                        CreatedAtUtc =
                            now,

                        ExpiresAtUtc =
                            refreshTokenExpiresAtUtc,

                        RevokedAtUtc =
                            null,

                        DeviceName =
                            deviceName
                    };


                _dbContext.RefreshSessions.Add(
                    refreshSession);


                /*
                 * Users + RefreshSessions
                 * зберігаються одним SaveChanges.
                 */
                await _dbContext.SaveChangesAsync();


                // =====================================================
                // JWT ACCESS TOKEN
                // =====================================================

                var accessTokenResult =
                    _jwtTokenService.CreateAccessToken(
                        user);


                return Ok(new
                {
                    ok = true,

                    email,

                    verified = true,

                    userId =
                        user.Id,

                    userCreated,

                    lastLoginAtUtc =
                        user.LastLoginAtUtc,

                    accessToken =
                        accessTokenResult.Token,

                    accessTokenExpiresAtUtc =
                        accessTokenResult.ExpiresAtUtc,

                    refreshToken,

                    refreshTokenExpiresAtUtc,

                    sessionId =
                        refreshSession.Id,

                    message =
                        userCreated
                            ? "Email підтверджено. Користувача і сесію створено."
                            : "Email підтверджено. Нову сесію створено."
                });
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Failed to verify OTP for {Email}.",
                    email);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        ok = false,
                        message =
                            "Не вдалося перевірити код підтвердження."
                    });
            }
        }

        // POST:
        // /api/auth/refresh
        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh(
            [FromBody] RefreshRequest request)
        {
            if (string.IsNullOrWhiteSpace(
                request.RefreshToken))
            {
                return BadRequest(new
                {
                    ok = false,
                    message =
                        "Refresh token не передано."
                });
            }

            try
            {
                var now =
                    DateTime.UtcNow;


                // RAW token ніколи не шукаємо в БД.
                // Спочатку отримуємо його SHA-256 hash.
                var refreshTokenHash =
                    _refreshTokenService.HashToken(
                        request.RefreshToken.Trim());


                // Знаходимо відповідну серверну сесію.
                var session =
                    await _dbContext.RefreshSessions
                        .Include(x => x.User)
                        .SingleOrDefaultAsync(
                            x => x.TokenHash ==
                                 refreshTokenHash);


                if (session == null)
                {
                    return Unauthorized(new
                    {
                        ok = false,
                        message =
                            "Refresh token недійсний."
                    });
                }


                if (session.RevokedAtUtc != null)
                {
                    return Unauthorized(new
                    {
                        ok = false,
                        message =
                            "Сесію вже відкликано."
                    });
                }


                if (session.ExpiresAtUtc <= now)
                {
                    return Unauthorized(new
                    {
                        ok = false,
                        message =
                            "Refresh token прострочений."
                    });
                }


                if (session.User == null)
                {
                    return Unauthorized(new
                    {
                        ok = false,
                        message =
                            "Користувача цієї сесії не знайдено."
                    });
                }


                // Створюємо новий короткоживучий JWT.
                var accessTokenResult =
                    _jwtTokenService.CreateAccessToken(
                        session.User);


                return Ok(new
                {
                    ok = true,

                    userId =
                        session.User.Id,

                    email =
                        session.User.Email,

                    accessToken =
                        accessTokenResult.Token,

                    accessTokenExpiresAtUtc =
                        accessTokenResult.ExpiresAtUtc,

                    refreshTokenExpiresAtUtc =
                        session.ExpiresAtUtc,

                    sessionId =
                        session.Id,

                    message =
                        "Access token успішно оновлено."
                });
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Failed to refresh access token.");

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        ok = false,
                        message =
                            "Не вдалося оновити access token."
                    });
            }
        }

        // POST:
        // /api/auth/logout
        [HttpPost("logout")]
        public async Task<IActionResult> Logout(
            [FromBody] LogoutRequest request)
        {
            if (string.IsNullOrWhiteSpace(
                request.RefreshToken))
            {
                return BadRequest(new
                {
                    ok = false,
                    message =
                        "Refresh token не передано."
                });
            }

            try
            {
                var refreshTokenHash =
                    _refreshTokenService.HashToken(
                        request.RefreshToken.Trim());


                var session =
                    await _dbContext.RefreshSessions
                        .SingleOrDefaultAsync(
                            x => x.TokenHash ==
                                 refreshTokenHash);


                if (session == null)
                {
                    return Unauthorized(new
                    {
                        ok = false,
                        message =
                            "Refresh token недійсний."
                    });
                }


                // Logout робимо ідемпотентним:
                // якщо сесію вже відкликано,
                // повторний logout не ламаємо.
                if (session.RevokedAtUtc == null)
                {
                    session.RevokedAtUtc =
                        DateTime.UtcNow;

                    await _dbContext.SaveChangesAsync();
                }


                return Ok(new
                {
                    ok = true,

                    sessionId =
                        session.Id,

                    revokedAtUtc =
                        session.RevokedAtUtc,

                    message =
                        "Сесію завершено."
                });
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Failed to logout refresh session.");

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        ok = false,
                        message =
                            "Не вдалося завершити сесію."
                    });
            }
        }

        // GET:
        // /api/auth/me
        [Authorize]
        [HttpGet("me")]
        public IActionResult Me()
        {
            var userIdValue =
                User.FindFirst(
                    ClaimTypes.NameIdentifier)
                    ?.Value;

            var email =
                User.FindFirst(
                    ClaimTypes.Email)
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


            return Ok(new
            {
                ok = true,
                userId,
                email,
                authenticated =
                    User.Identity?.IsAuthenticated
                    ?? false
            });
        }
    }

    public sealed class RequestCodeRequest
    {
        public string Email { get; set; } =
            string.Empty;
    }


    public sealed class VerifyCodeRequest
    {
        public string Email { get; set; } =
            string.Empty;

        public string Code { get; set; } =
            string.Empty;

        public string? DeviceName { get; set; }
    }


    public sealed class RefreshRequest
    {
        public string RefreshToken { get; set; } =
            string.Empty;
    }


    public sealed class LogoutRequest
    {
        public string RefreshToken { get; set; } =
            string.Empty;
    }
}