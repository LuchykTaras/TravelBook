using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TravelBook.Services
{
    public sealed class LocalSessionService
    {
        // =====================================================
        // STORAGE
        // =====================================================

        private static readonly string SessionDirectory =
            Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "TravelBook",
                "Auth");


        private static readonly string SessionFilePath =
            Path.Combine(
                SessionDirectory,
                "session.dat");


        /*
         * Це не секретний ключ.
         *
         * Це додаткова entropy для Windows DPAPI,
         * щоб дані були прив'язані ще й до TravelBook.
         */
        private static readonly byte[] AdditionalEntropy =
            Encoding.UTF8.GetBytes(
                "TravelBook.LocalSession.v1");


        private static readonly JsonSerializerOptions JsonOptions =
            new()
            {
                PropertyNameCaseInsensitive = true,
                WriteIndented = false
            };


        // =====================================================
        // SAVE
        // =====================================================

        public async Task SaveAsync(
            LocalSession session,
            CancellationToken cancellationToken = default)
        {
            if (session == null)
            {
                throw new ArgumentNullException(
                    nameof(session));
            }


            if (string.IsNullOrWhiteSpace(
                session.RefreshToken))
            {
                throw new InvalidOperationException(
                    "Refresh token cannot be empty.");
            }


            Directory.CreateDirectory(
                SessionDirectory);


            /*
             * Серіалізуємо локальну сесію.
             */
            string json =
                JsonSerializer.Serialize(
                    session,
                    JsonOptions);


            byte[] plainBytes =
                Encoding.UTF8.GetBytes(
                    json);


            /*
             * Шифруємо Windows DPAPI.
             *
             * CurrentUser означає:
             * розшифрувати зможе тільки
             * цей Windows-користувач.
             */
            byte[] protectedBytes =
                ProtectedData.Protect(
                    plainBytes,
                    AdditionalEntropy,
                    DataProtectionScope.CurrentUser);


            /*
             * Записуємо спочатку у тимчасовий файл,
             * щоб не залишити напівзаписану сесію
             * у випадку аварійного завершення.
             */
            string temporaryPath =
                SessionFilePath + ".tmp";


            await File.WriteAllBytesAsync(
                temporaryPath,
                protectedBytes,
                cancellationToken);


            File.Move(
                temporaryPath,
                SessionFilePath,
                true);
        }


        // =====================================================
        // LOAD
        // =====================================================

        public async Task<LocalSession?> LoadAsync(
            CancellationToken cancellationToken = default)
        {
            if (!File.Exists(
                SessionFilePath))
            {
                return null;
            }


            try
            {
                byte[] protectedBytes =
                    await File.ReadAllBytesAsync(
                        SessionFilePath,
                        cancellationToken);


                if (protectedBytes.Length == 0)
                {
                    Delete();
                    return null;
                }


                byte[] plainBytes =
                    ProtectedData.Unprotect(
                        protectedBytes,
                        AdditionalEntropy,
                        DataProtectionScope.CurrentUser);


                string json =
                    Encoding.UTF8.GetString(
                        plainBytes);


                var session =
                    JsonSerializer.Deserialize<LocalSession>(
                        json,
                        JsonOptions);


                if (session == null ||
                    string.IsNullOrWhiteSpace(
                        session.RefreshToken))
                {
                    Delete();
                    return null;
                }


                /*
                 * Якщо refresh token вже точно прострочений,
                 * немає сенсу звертатися з ним до API.
                 */
                if (session.RefreshTokenExpiresAtUtc
                    <= DateTime.UtcNow)
                {
                    Delete();
                    return null;
                }


                return session;
            }
            catch (
                CryptographicException)
            {
                /*
                 * Файл може бути скопійований
                 * від іншого Windows-користувача
                 * або пошкоджений.
                 */
                Delete();

                return null;
            }
            catch (
                JsonException)
            {
                Delete();

                return null;
            }
            catch (
                IOException)
            {
                return null;
            }
        }


        // =====================================================
        // DELETE
        // =====================================================

        public void Delete()
        {
            try
            {
                if (File.Exists(
                    SessionFilePath))
                {
                    File.Delete(
                        SessionFilePath);
                }


                string temporaryPath =
                    SessionFilePath + ".tmp";


                if (File.Exists(
                    temporaryPath))
                {
                    File.Delete(
                        temporaryPath);
                }
            }
            catch
            {
                /*
                 * Logout не повинен падати лише через те,
                 * що Windows тимчасово заблокував файл.
                 */
            }
        }


        // =====================================================
        // EXISTS
        // =====================================================

        public bool Exists()
        {
            return File.Exists(
                SessionFilePath);
        }


        // =====================================================
        // PATH — лише для діагностики
        // =====================================================

        public string GetSessionFilePath()
        {
            return SessionFilePath;
        }
    }


    // =========================================================
    // LOCAL SESSION MODEL
    // =========================================================

    public sealed class LocalSession
    {
        public Guid UserId { get; set; }

        public Guid SessionId { get; set; }


        public string Email { get; set; } =
            string.Empty;


        /*
         * Єдиний секрет,
         * який ми зберігаємо між запусками програми.
         *
         * Весь файл зашифрований DPAPI.
         */
        public string RefreshToken { get; set; } =
            string.Empty;


        public DateTime RefreshTokenExpiresAtUtc
        {
            get;
            set;
        }


        public DateTime SavedAtUtc { get; set; } =
            DateTime.UtcNow;
    }
}