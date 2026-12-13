using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using TravelBook.Api.Models;

namespace TravelBook.Api.Services
{
    public sealed class JwtTokenService
    {
        private readonly string _issuer;
        private readonly string _audience;
        private readonly int _accessTokenMinutes;
        private readonly SymmetricSecurityKey _signingKey;


        public JwtTokenService(
            IConfiguration configuration)
        {
            _issuer =
                configuration["Jwt:Issuer"]
                ?? throw new InvalidOperationException(
                    "Jwt:Issuer is not configured.");

            _audience =
                configuration["Jwt:Audience"]
                ?? throw new InvalidOperationException(
                    "Jwt:Audience is not configured.");

            var signingKey =
                configuration["Jwt:SigningKey"];

            if (string.IsNullOrWhiteSpace(signingKey))
            {
                throw new InvalidOperationException(
                    "Jwt:SigningKey is not configured.");
            }

            _accessTokenMinutes =
                configuration.GetValue<int?>(
                    "Jwt:AccessTokenMinutes")
                ?? 15;

            if (_accessTokenMinutes <= 0)
            {
                throw new InvalidOperationException(
                    "Jwt:AccessTokenMinutes must be greater than zero.");
            }

            _signingKey =
                new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(
                        signingKey));
        }


        public JwtAccessTokenResult CreateAccessToken(
            ApiUser user)
        {
            var now =
                DateTime.UtcNow;

            var expiresAtUtc =
                now.AddMinutes(
                    _accessTokenMinutes);


            var claims =
                new List<Claim>
                {
                    new(
                        ClaimTypes.NameIdentifier,
                        user.Id.ToString()),

                    new(
                        ClaimTypes.Email,
                        user.Email),

                    new(
                        JwtRegisteredClaimNames.Sub,
                        user.Id.ToString()),

                    new(
                        JwtRegisteredClaimNames.Email,
                        user.Email),

                    new(
                        JwtRegisteredClaimNames.Jti,
                        Guid.NewGuid().ToString())
                };


            var credentials =
                new SigningCredentials(
                    _signingKey,
                    SecurityAlgorithms.HmacSha256);


            var token =
                new JwtSecurityToken(
                    issuer: _issuer,
                    audience: _audience,
                    claims: claims,
                    notBefore: now,
                    expires: expiresAtUtc,
                    signingCredentials: credentials);


            var tokenValue =
                new JwtSecurityTokenHandler()
                    .WriteToken(token);


            return new JwtAccessTokenResult(
                tokenValue,
                expiresAtUtc);
        }
    }


    public sealed record JwtAccessTokenResult(
        string Token,
        DateTime ExpiresAtUtc);
}