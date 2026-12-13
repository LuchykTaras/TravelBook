using System.Net;
using System.Windows;
using TravelBook.Services;
using System.Threading.Tasks;

namespace TravelBook.UI
{
    public partial class MainWindow : Window
    {
        private readonly AuthApiService _authApiService;

        private readonly LocalSessionService _localSessionService;

        private bool _sessionRestoreStarted;


        private enum SessionRestoreResult
        {
            Restored,
            NoLocalSession,
            Unauthorized,
            TemporarilyUnavailable
        }


        public MainWindow()
        {
            InitializeComponent();


            _authApiService =
                new AuthApiService();

            _localSessionService =
                new LocalSessionService();


            Loaded +=
                MainWindow_Loaded;


            MainFrame.Navigate(
                new CitiesPage());
        }

        // =========================================================
        // AUTOMATIC SESSION RESTORE
        // =========================================================

        private async void MainWindow_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            await RestoreSessionAsync();
        }


        private async Task RestoreSessionAsync()
        {
            /*
             * Цей guard стосується ТІЛЬКИ
             * автоматичного refresh при старті.
             */
            if (_sessionRestoreStarted)
            {
                return;
            }


            _sessionRestoreStarted =
                true;


            await TryRestoreSessionAsync();
        }


        // =========================================================
        // TRY RESTORE SESSION
        // =========================================================

        private async Task<SessionRestoreResult>
            TryRestoreSessionAsync()
        {

            try
            {
                // =================================================
                // 1. LOAD LOCAL DPAPI SESSION
                // =================================================

                var localSession =
                    await _localSessionService
                        .LoadAsync();


                if (localSession == null ||
                    string.IsNullOrWhiteSpace(
                        localSession.RefreshToken))
                {
                    App.AuthSession.Clear();


                    System.Diagnostics.Debug.WriteLine(
                        "TravelBook AUTH: local session not found.");


                    return SessionRestoreResult
                        .NoLocalSession;
                }




                // =================================================
                // 2. REFRESH ACCESS TOKEN
                // =================================================

                var result =
                    await _authApiService
                        .RefreshAsync(
                            localSession.RefreshToken);


                // =================================================
                // 3. SUCCESS
                // =================================================

                if (result.IsSuccess &&
                    result.Data != null &&
                    !string.IsNullOrWhiteSpace(
                        result.Data.AccessToken))
                {
                    App.AuthSession.SetAuthenticated(
                        result.Data.UserId,
                        result.Data.SessionId,
                        result.Data.Email,
                        result.Data.AccessToken,
                        result.Data.AccessTokenExpiresAtUtc);


                    System.Diagnostics.Debug.WriteLine(
                        "TravelBook AUTH: session restored successfully.");


                    return SessionRestoreResult
                        .Restored;
                }


                // =================================================
                // 4. SESSION INVALID / REVOKED / EXPIRED
                // =================================================

                if (result.StatusCode ==
                    HttpStatusCode.Unauthorized)
                {
                    _localSessionService.Delete();

                    App.AuthSession.Clear();


                    System.Diagnostics.Debug.WriteLine(
                        "TravelBook AUTH: local session removed because server returned 401.");


                    return SessionRestoreResult
                        .Unauthorized;
                }


                // =================================================
                // 5. TEMPORARY SERVER PROBLEM
                // =================================================

                /*
                 * session.dat тут НЕ видаляємо.
                 *
                 * Користувач зможе натиснути
                 * "Традиції" ще раз і повторити refresh
                 * БЕЗ перезапуску програми.
                 */
                App.AuthSession.Clear();


                System.Diagnostics.Debug.WriteLine(
                    "TravelBook AUTH: session restore temporarily failed. "
                    + result.ErrorMessage);


                return SessionRestoreResult
                    .TemporarilyUnavailable;
            }
            catch (Exception exception)
            {
                /*
                 * Помилка мережі/API не повинна
                 * знищувати локальний refresh token.
                 */
                App.AuthSession.Clear();


                System.Diagnostics.Debug.WriteLine(
                    "TravelBook AUTH restore error: "
                    + exception.Message);


                return SessionRestoreResult
                    .TemporarilyUnavailable;
            }
        }

        // =========================================================
        // CURRENT ACCESS TOKEN CHECK
        // =========================================================

        private bool HasUsableAccessToken()
        {
            if (!App.AuthSession.IsAuthenticated)
            {
                return false;
            }


            /*
             * 30 секунд запасу:
             * токен, який майже закінчився,
             * уже вважаємо таким, що потребує refresh.
             */
            return App.AuthSession
                .AccessTokenExpiresAtUtc >
                DateTime.UtcNow.AddSeconds(30);
        }

        private void BtnCities_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(new CitiesPage());
        }

        private async void BtnTraditions_Click(
    object sender,
    RoutedEventArgs e)
        {
            // =====================================================
            // 1. ACCESS TOKEN ЩЕ ЖИВИЙ
            // =====================================================

            if (HasUsableAccessToken())
            {
                OpenTraditions();

                return;
            }


            // =====================================================
            // 2. ПРОБУЄМО LOCAL REFRESH SESSION
            // =====================================================

            var restoreResult =
                await TryRestoreSessionAsync();


            if (restoreResult ==
                SessionRestoreResult.Restored)
            {
                OpenTraditions();

                return;
            }


            // =====================================================
            // 3. API / NETWORK TEMPORARILY UNAVAILABLE
            // =====================================================

            if (restoreResult ==
                SessionRestoreResult.TemporarilyUnavailable)
            {
                MessageBox.Show(
                    "Не вдалося перевірити авторизацію."
                    + Environment.NewLine
                    + Environment.NewLine
                    + "TravelBook API зараз недоступний."
                    + Environment.NewLine
                    + "Локальну сесію збережено."
                    + Environment.NewLine
                    + "Спробуйте відкрити «Традиції» ще раз пізніше.",
                    "TravelBook",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }


            // =====================================================
            // 4. NO SESSION / SESSION REVOKED
            // =====================================================

            await LoginAndOpenTraditionsAsync();
        }

        private void BtnRoutes_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(new RoutePage());
        }

        private void BtnBudget_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(new BudgetPage());
        }

        // =========================================================
        // BEST LOGIN FLOW
        // =========================================================

        private Task LoginAndOpenTraditionsAsync()
        {
            var loginWindow =
                new BestLoginWindow();


            loginWindow.Owner =
                this;


            bool? loginResult =
                loginWindow.ShowDialog();


            if (loginResult != true)
            {
                return Task.CompletedTask;
            }


            /*
             * BestLoginWindow уже пройшов:
             *
             * email
             * ↓
             * request-code
             * ↓
             * OTP window
             * ↓
             * verify-code
             *
             * А OtpVerificationWindow уже зберіг
             * refresh token через LocalSessionService.
             */


            if (string.IsNullOrWhiteSpace(
                loginWindow.AccessToken))
            {
                MessageBox.Show(
                    "Вхід завершився без access token.",
                    "TravelBook",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return Task.CompletedTask;
            }


            // =====================================================
            // ACCESS TOKEN → ТІЛЬКИ RAM
            // =====================================================

            App.AuthSession.SetAuthenticated(
                loginWindow.UserId,
                loginWindow.SessionId,
                loginWindow.Email,
                loginWindow.AccessToken,
                loginWindow.AccessTokenExpiresAtUtc);


            OpenTraditions();


            return Task.CompletedTask;
        }

        // =========================================================
        // OPEN PROTECTED TRADITIONS PAGE
        // =========================================================

        private void OpenTraditions()
        {
            if (!HasUsableAccessToken())
            {
                return;
            }


            MainFrame.Navigate(
                new TraditionsPage());
        }

        // =========================================================
        // LOGOUT
        // =========================================================

        private async void BtnLogout_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!BtnLogout.IsEnabled)
            {
                return;
            }


            BtnLogout.IsEnabled =
                false;


            string? serverWarning =
                null;


            try
            {
                // =================================================
                // 1. LOAD LOCAL REFRESH SESSION
                // =================================================

                var localSession =
                    await _localSessionService
                        .LoadAsync();


                // =================================================
                // 2. REVOKE SESSION ON SERVER
                // =================================================

                if (localSession != null &&
                    !string.IsNullOrWhiteSpace(
                        localSession.RefreshToken))
                {
                    var result =
                        await _authApiService
                            .LogoutAsync(
                                localSession.RefreshToken);


                    /*
                     * 401 тут теж вважаємо нормальним
                     * результатом локального logout.
                     *
                     * Це означає, що refresh-сесія
                     * вже недійсна / відкликана.
                     */
                    if (!result.IsSuccess &&
                        result.StatusCode !=
                            HttpStatusCode.Unauthorized)
                    {
                        serverWarning =
                            result.ErrorMessage
                            ?? "Не вдалося відкликати серверну сесію.";
                    }
                }
            }
            catch (Exception exception)
            {
                /*
                 * Навіть якщо API недоступний,
                 * користувача все одно
                 * розлогінюємо на цьому ПК.
                 */
                serverWarning =
                    "Не вдалося зв'язатися із сервером."
                    + Environment.NewLine
                    + exception.Message;
            }
            finally
            {
                // =================================================
                // 3. DELETE LOCAL REFRESH TOKEN
                // =================================================

                _localSessionService.Delete();


                // =================================================
                // 4. DELETE ACCESS TOKEN FROM RAM
                // =================================================

                App.AuthSession.Clear();


                BtnLogout.IsEnabled =
                    true;


                // Повертаємо користувача
                // на звичайну стартову сторінку.
                MainFrame.Navigate(
                    new CitiesPage());
            }


            // =====================================================
            // 5. RESULT
            // =====================================================

            if (serverWarning == null)
            {
                MessageBox.Show(
                    "Ви успішно вийшли з TravelBook.",
                    "TravelBook",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show(
                    "На цьому ПК локальну сесію завершено."
                    + Environment.NewLine
                    + Environment.NewLine
                    + serverWarning,
                    "TravelBook",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
    }
}