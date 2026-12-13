using System.Security.Cryptography;
using System.Text;

namespace TravelBook.Api.Services
{
    public sealed class RefreshTokenService
    {
        private const int TokenSizeBytes = 64;


        // =====================================================
        // СТВОРЕННЯ RAW REFRESH TOKEN
        // =====================================================

        public string CreateToken()
        {
            byte[] bytes =
                RandomNumberGenerator.GetBytes(
                    TokenSizeBytes);

            /*
             * 64 випадкові байти =
             * 512 біт криптографічної ентропії.
             *
             * У клієнт повертаємо RAW token.
             * У БД його НЕ записуємо.
             */
            return Convert.ToHexString(bytes);
        }


        // =====================================================
        // SHA-256 HASH
        // =====================================================

        public string HashToken(
            string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new ArgumentException(
                    "Refresh token cannot be empty.",
                    nameof(token));
            }

            byte[] tokenBytes =
                Encoding.UTF8.GetBytes(token);

            byte[] hashBytes =
                SHA256.HashData(tokenBytes);

            return Convert.ToHexString(hashBytes);
        }
    }
}