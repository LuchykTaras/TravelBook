using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace TravelBook.Services
{
    public sealed class TraditionsApiService
    {
        private const string ApiBaseUrl =
            "https://localhost:7090";


        private readonly HttpClient _httpClient;


        public TraditionsApiService()
        {
            _httpClient =
                new HttpClient
                {
                    BaseAddress =
                        new Uri(ApiBaseUrl),

                    Timeout =
                        TimeSpan.FromSeconds(20)
                };
        }


        // =========================================================
        // GET PROTECTED TRADITIONS
        // =========================================================

        public async Task<TraditionsApiResult>
            GetTraditionsAsync(
                string accessToken)
        {
            if (string.IsNullOrWhiteSpace(
                accessToken))
            {
                return TraditionsApiResult.Fail(
                    HttpStatusCode.Unauthorized,
                    "Access token відсутній.");
            }


            try
            {
                using var request =
                    new HttpRequestMessage(
                        HttpMethod.Get,
                        "/api/traditions");


                request.Headers.Authorization =
                    new AuthenticationHeaderValue(
                        "Bearer",
                        accessToken);


                using var response =
                    await _httpClient.SendAsync(
                        request);


                if (response.StatusCode ==
                    HttpStatusCode.Unauthorized)
                {
                    return TraditionsApiResult.Fail(
                        response.StatusCode,
                        "Сервер відхилив access token.");
                }


                if (!response.IsSuccessStatusCode)
                {
                    var errorText =
                        await response.Content
                            .ReadAsStringAsync();


                    return TraditionsApiResult.Fail(
                        response.StatusCode,
                        string.IsNullOrWhiteSpace(
                            errorText)
                            ? "Не вдалося завантажити серверні традиції."
                            : errorText);
                }


                var data =
                    await response.Content
                        .ReadFromJsonAsync<
                            TraditionsApiResponse>(
                            new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive =
                                    true
                            });


                if (data == null)
                {
                    return TraditionsApiResult.Fail(
                        response.StatusCode,
                        "Сервер повернув порожню відповідь.");
                }


                return TraditionsApiResult.Success(
                    data);
            }
            catch (TaskCanceledException)
            {
                return TraditionsApiResult.Fail(
                    null,
                    "TravelBook API не відповів вчасно.");
            }
            catch (HttpRequestException exception)
            {
                return TraditionsApiResult.Fail(
                    null,
                    "Не вдалося підключитися до TravelBook API."
                    + Environment.NewLine
                    + exception.Message);
            }
            catch (Exception exception)
            {
                return TraditionsApiResult.Fail(
                    null,
                    "Помилка отримання серверних традицій."
                    + Environment.NewLine
                    + exception.Message);
            }
        }
    }


    // =============================================================
    // API RESPONSE
    // =============================================================

    public sealed class TraditionsApiResponse
    {
        public bool Ok { get; set; }

        public Guid UserId { get; set; }

        public int Count { get; set; }

        public List<ServerTraditionDto>
            Traditions
        { get; set; } =
            new();
    }


    // =============================================================
    // SERVER TRADITION DTO
    // =============================================================

    public sealed class ServerTraditionDto
    {
        public Guid Id { get; set; }

        public string Title { get; set; } =
            string.Empty;

        public string Description { get; set; } =
            string.Empty;

        public string Country { get; set; } =
            string.Empty;

        public string CityOrVillage { get; set; } =
            string.Empty;

        public string Category { get; set; } =
            string.Empty;

        public string? ImageUrl { get; set; }

        public Guid CreatedByUserId { get; set; }

        public DateTime CreatedAtUtc { get; set; }
    }


    // =============================================================
    // CLIENT RESULT
    // =============================================================

    public sealed class TraditionsApiResult
    {
        public bool IsSuccess { get; private set; }

        public HttpStatusCode?
            StatusCode
        { get; private set; }

        public string?
            ErrorMessage
        { get; private set; }

        public TraditionsApiResponse?
            Data
        { get; private set; }


        public static TraditionsApiResult Success(
            TraditionsApiResponse data)
        {
            return new TraditionsApiResult
            {
                IsSuccess = true,
                StatusCode = HttpStatusCode.OK,
                Data = data
            };
        }


        public static TraditionsApiResult Fail(
            HttpStatusCode? statusCode,
            string message)
        {
            return new TraditionsApiResult
            {
                IsSuccess = false,
                StatusCode = statusCode,
                ErrorMessage = message
            };
        }
    }
}