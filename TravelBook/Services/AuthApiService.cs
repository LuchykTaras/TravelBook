using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace TravelBook.Services
{
    public sealed class AuthApiService
    {
        // =====================================================
        // API ADDRESS
        // =====================================================

        /*
         * Поки API працює локально у Visual Studio.
         *
         * Після розгортання сервера замінимо
         * тільки цю адресу на production HTTPS URL.
         */
        private static readonly Uri ApiBaseAddress =
            new("https://localhost:7090/");


        private static readonly HttpClient HttpClient =
            new()
            {
                BaseAddress = ApiBaseAddress,
                Timeout = TimeSpan.FromSeconds(30)
            };


        private static readonly JsonSerializerOptions JsonOptions =
            new()
            {
                PropertyNameCaseInsensitive = true
            };


        // =====================================================
        // REQUEST OTP
        // =====================================================

        public async Task<ApiResult<RequestCodeResponse>>
            RequestCodeAsync(
                string email,
                CancellationToken cancellationToken = default)
        {
            var request =
                new RequestCodeRequest
                {
                    Email = email
                };


            return await PostAsync<
                RequestCodeRequest,
                RequestCodeResponse>(
                    "api/auth/request-code",
                    request,
                    cancellationToken);
        }


        // =====================================================
        // VERIFY OTP
        // =====================================================

        public async Task<ApiResult<VerifyCodeResponse>>
            VerifyCodeAsync(
                string email,
                string code,
                CancellationToken cancellationToken = default)
        {
            var request =
                new VerifyCodeRequest
                {
                    Email = email,
                    Code = code,

                    /*
                     * Назва конкретного ПК.
                     *
                     * Сервер запише її
                     * в RefreshSessions.DeviceName.
                     */
                    DeviceName =
                        Environment.MachineName
                };


            return await PostAsync<
                VerifyCodeRequest,
                VerifyCodeResponse>(
                    "api/auth/verify-code",
                    request,
                    cancellationToken);
        }


        // =====================================================
        // REFRESH ACCESS TOKEN
        // =====================================================

        public async Task<ApiResult<RefreshResponse>>
            RefreshAsync(
                string refreshToken,
                CancellationToken cancellationToken = default)
        {
            var request =
                new RefreshRequest
                {
                    RefreshToken =
                        refreshToken
                };


            return await PostAsync<
                RefreshRequest,
                RefreshResponse>(
                    "api/auth/refresh",
                    request,
                    cancellationToken);
        }


        // =====================================================
        // LOGOUT
        // =====================================================

        public async Task<ApiResult<LogoutResponse>>
            LogoutAsync(
                string refreshToken,
                CancellationToken cancellationToken = default)
        {
            var request =
                new LogoutRequest
                {
                    RefreshToken =
                        refreshToken
                };


            return await PostAsync<
                LogoutRequest,
                LogoutResponse>(
                    "api/auth/logout",
                    request,
                    cancellationToken);
        }


        // =====================================================
        // CURRENT USER
        // =====================================================

        public async Task<ApiResult<MeResponse>>
            GetMeAsync(
                string accessToken,
                CancellationToken cancellationToken = default)
        {
            using var request =
                new HttpRequestMessage(
                    HttpMethod.Get,
                    "api/auth/me");


            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    accessToken);


            return await SendAsync<MeResponse>(
                request,
                cancellationToken);
        }


        // =====================================================
        // GENERIC POST
        // =====================================================

        private static async Task<ApiResult<TResponse>>
            PostAsync<TRequest, TResponse>(
                string relativeUrl,
                TRequest body,
                CancellationToken cancellationToken)
        {
            using var request =
                new HttpRequestMessage(
                    HttpMethod.Post,
                    relativeUrl);


            request.Content =
                JsonContent.Create(body);


            return await SendAsync<TResponse>(
                request,
                cancellationToken);
        }


        // =====================================================
        // SEND REQUEST
        // =====================================================

        private static async Task<ApiResult<TResponse>>
            SendAsync<TResponse>(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
        {
            try
            {
                using var response =
                    await HttpClient.SendAsync(
                        request,
                        cancellationToken);


                string responseBody =
                    await response.Content.ReadAsStringAsync(
                        cancellationToken);


                /*
                 * Успішна HTTP-відповідь.
                 */
                if (response.IsSuccessStatusCode)
                {
                    TResponse? data =
                        JsonSerializer.Deserialize<TResponse>(
                            responseBody,
                            JsonOptions);


                    if (data == null)
                    {
                        return ApiResult<TResponse>.Failure(
                            response.StatusCode,
                            "API повернув порожню або некоректну відповідь.");
                    }


                    return ApiResult<TResponse>.Success(
                        response.StatusCode,
                        data);
                }


                /*
                 * 400 / 401 / 500 тощо.
                 *
                 * Пробуємо витягнути message,
                 * який повернув наш TravelBook.Api.
                 */
                string errorMessage =
                    TryReadErrorMessage(
                        responseBody)
                    ?? $"HTTP {(int)response.StatusCode} {response.StatusCode}";


                return ApiResult<TResponse>.Failure(
                    response.StatusCode,
                    errorMessage);
            }
            catch (TaskCanceledException)
            {
                return ApiResult<TResponse>.Failure(
                    HttpStatusCode.RequestTimeout,
                    "Сервер не відповів вчасно.");
            }
            catch (HttpRequestException exception)
            {
                return ApiResult<TResponse>.Failure(
                    HttpStatusCode.ServiceUnavailable,
                    "Не вдалося підключитися до TravelBook API."
                    + Environment.NewLine
                    + exception.Message);
            }
            catch (Exception exception)
            {
                return ApiResult<TResponse>.Failure(
                    HttpStatusCode.InternalServerError,
                    "Помилка під час звернення до TravelBook API."
                    + Environment.NewLine
                    + exception.Message);
            }
        }


        // =====================================================
        // READ API ERROR
        // =====================================================

        private static string? TryReadErrorMessage(
            string responseBody)
        {
            if (string.IsNullOrWhiteSpace(
                responseBody))
            {
                return null;
            }


            try
            {
                var error =
                    JsonSerializer.Deserialize<ApiErrorResponse>(
                        responseBody,
                        JsonOptions);


                return string.IsNullOrWhiteSpace(
                    error?.Message)
                    ? null
                    : error.Message;
            }
            catch
            {
                return null;
            }
        }
    }


    // =========================================================
    // GENERIC RESULT
    // =========================================================

    public sealed class ApiResult<T>
    {
        private ApiResult(
            bool isSuccess,
            HttpStatusCode statusCode,
            T? data,
            string? errorMessage)
        {
            IsSuccess = isSuccess;
            StatusCode = statusCode;
            Data = data;
            ErrorMessage = errorMessage;
        }


        public bool IsSuccess { get; }

        public HttpStatusCode StatusCode { get; }

        public T? Data { get; }

        public string? ErrorMessage { get; }


        public static ApiResult<T> Success(
            HttpStatusCode statusCode,
            T data)
        {
            return new ApiResult<T>(
                true,
                statusCode,
                data,
                null);
        }


        public static ApiResult<T> Failure(
            HttpStatusCode statusCode,
            string errorMessage)
        {
            return new ApiResult<T>(
                false,
                statusCode,
                default,
                errorMessage);
        }
    }


    // =========================================================
    // REQUEST DTOs
    // =========================================================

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


    // =========================================================
    // RESPONSE DTOs
    // =========================================================

    public sealed class RequestCodeResponse
    {
        public bool Ok { get; set; }

        public string Email { get; set; } =
            string.Empty;

        public int ExpiresInSeconds { get; set; }

        public string Message { get; set; } =
            string.Empty;
    }


    public sealed class VerifyCodeResponse
    {
        public bool Ok { get; set; }

        public string Email { get; set; } =
            string.Empty;

        public bool Verified { get; set; }

        public Guid UserId { get; set; }

        public bool UserCreated { get; set; }

        public DateTime? LastLoginAtUtc { get; set; }

        public string AccessToken { get; set; } =
            string.Empty;

        public DateTime AccessTokenExpiresAtUtc
        {
            get;
            set;
        }

        public string RefreshToken { get; set; } =
            string.Empty;

        public DateTime RefreshTokenExpiresAtUtc
        {
            get;
            set;
        }

        public Guid SessionId { get; set; }

        public string Message { get; set; } =
            string.Empty;
    }


    public sealed class RefreshResponse
    {
        public bool Ok { get; set; }

        public Guid UserId { get; set; }

        public string Email { get; set; } =
            string.Empty;

        public string AccessToken { get; set; } =
            string.Empty;

        public DateTime AccessTokenExpiresAtUtc
        {
            get;
            set;
        }

        public DateTime RefreshTokenExpiresAtUtc
        {
            get;
            set;
        }

        public Guid SessionId { get; set; }

        public string Message { get; set; } =
            string.Empty;
    }


    public sealed class LogoutResponse
    {
        public bool Ok { get; set; }

        public Guid SessionId { get; set; }

        public DateTime? RevokedAtUtc { get; set; }

        public string Message { get; set; } =
            string.Empty;
    }


    public sealed class MeResponse
    {
        public bool Ok { get; set; }

        public Guid UserId { get; set; }

        public string Email { get; set; } =
            string.Empty;

        public bool Authenticated { get; set; }
    }


    public sealed class ApiErrorResponse
    {
        public bool Ok { get; set; }

        public string Message { get; set; } =
            string.Empty;
    }
}