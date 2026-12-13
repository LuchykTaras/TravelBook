using System.Windows;
using System.Windows.Input;
using TravelBook.Services;

namespace TravelBook.UI
{
    public partial class OtpVerificationWindow : Window
    {
        private readonly string _email;

        private readonly AuthApiService _authApiService;

        private readonly LocalSessionService _localSessionService;

        private bool _requestInProgress;


        public OtpVerificationWindow(
            string email)
        {
            InitializeComponent();

            _email =
                email.Trim().ToLowerInvariant();

            _authApiService =
                new AuthApiService();

            _localSessionService =
                new LocalSessionService();


            TxtEmailInfo.Text =
                "Ми надіслали 6-значний код на:"
                + Environment.NewLine
                + _email;


            Loaded +=
                OtpVerificationWindow_Loaded;
        }


        // =====================================================
        // РЕЗУЛЬТАТ УСПІШНОГО ВХОДУ
        // =====================================================

        public Guid UserId { get; private set; }

        public Guid SessionId { get; private set; }

        public string Email { get; private set; } =
            string.Empty;

        public string AccessToken { get; private set; } =
            string.Empty;

        public DateTime AccessTokenExpiresAtUtc
        {
            get;
            private set;
        }


        // =====================================================
        // WINDOW LOADED
        // =====================================================

        private void OtpVerificationWindow_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            TxtCode.Focus();
        }


        // =====================================================
        // VERIFY BUTTON
        // =====================================================

        private async void BtnVerify_Click(
            object sender,
            RoutedEventArgs e)
        {
            await VerifyAsync();
        }


        private async Task VerifyAsync()
        {
            if (_requestInProgress)
            {
                return;
            }


            string code =
                TxtCode.Text.Trim();


            // =================================================
            // VALIDATION
            // =================================================

            if (code.Length != 6)
            {
                ShowError(
                    "Введіть 6-значний код.");

                TxtCode.Focus();

                return;
            }


            foreach (char character in code)
            {
                if (!char.IsDigit(
                    character))
                {
                    ShowError(
                        "Код повинен містити лише цифри.");

                    TxtCode.Focus();

                    return;
                }
            }


            try
            {
                SetBusy(true);

                ShowStatus(
                    "Перевіряємо код...");


                // =================================================
                // VERIFY OTP
                // =================================================

                var result =
                    await _authApiService
                        .VerifyCodeAsync(
                            _email,
                            code);


                if (!result.IsSuccess ||
                    result.Data == null)
                {
                    ShowError(
                        result.ErrorMessage
                        ?? "Не вдалося підтвердити код.");

                    TxtCode.SelectAll();

                    TxtCode.Focus();

                    return;
                }


                var auth =
                    result.Data;


                if (!auth.Verified ||
                    string.IsNullOrWhiteSpace(
                        auth.RefreshToken) ||
                    string.IsNullOrWhiteSpace(
                        auth.AccessToken))
                {
                    ShowError(
                        "API не повернув повну сесію авторизації.");

                    return;
                }


                // =================================================
                // SAVE REFRESH SESSION LOCALLY
                // =================================================

                var localSession =
                    new LocalSession
                    {
                        UserId =
                            auth.UserId,

                        SessionId =
                            auth.SessionId,

                        Email =
                            auth.Email,

                        RefreshToken =
                            auth.RefreshToken,

                        RefreshTokenExpiresAtUtc =
                            auth.RefreshTokenExpiresAtUtc,

                        SavedAtUtc =
                            DateTime.UtcNow
                    };


                try
                {
                    await _localSessionService
                        .SaveAsync(
                            localSession);
                }
                catch
                {
                    /*
                     * Сервер уже створив refresh-session,
                     * але локально ми її не змогли
                     * безпечно зберегти.
                     *
                     * Відкликаємо цю сесію на сервері,
                     * щоб не залишати "висячу" активну сесію.
                     */
                    try
                    {
                        await _authApiService
                            .LogoutAsync(
                                auth.RefreshToken);
                    }
                    catch
                    {
                        // Best effort.
                    }


                    ShowError(
                        "Код підтверджено, але не вдалося "
                        + "безпечно зберегти локальну сесію.");

                    return;
                }


                // =================================================
                // ACCESS TOKEN ЗАЛИШАЄТЬСЯ ЛИШЕ В RAM
                // =================================================

                UserId =
                    auth.UserId;

                SessionId =
                    auth.SessionId;

                Email =
                    auth.Email;

                AccessToken =
                    auth.AccessToken;

                AccessTokenExpiresAtUtc =
                    auth.AccessTokenExpiresAtUtc;


                ShowSuccess(
                    "Вхід успішний.");


                DialogResult =
                    true;
            }
            catch (Exception exception)
            {
                ShowError(
                    "Не вдалося завершити вхід."
                    + Environment.NewLine
                    + Environment.NewLine
                    + exception.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }


        // =====================================================
        // RESEND OTP
        // =====================================================

        private async void BtnResend_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_requestInProgress)
            {
                return;
            }


            try
            {
                SetBusy(true);

                ShowStatus(
                    "Надсилаємо новий код...");


                var result =
                    await _authApiService
                        .RequestCodeAsync(
                            _email);


                if (!result.IsSuccess ||
                    result.Data == null)
                {
                    ShowError(
                        result.ErrorMessage
                        ?? "Не вдалося повторно надіслати код.");

                    return;
                }


                TxtCode.Clear();

                TxtCode.Focus();


                ShowSuccess(
                    result.Data.Message);
            }
            catch (Exception exception)
            {
                ShowError(
                    "Не вдалося повторно надіслати код."
                    + Environment.NewLine
                    + exception.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }


        // =====================================================
        // NUMERIC INPUT
        // =====================================================

        private void TxtCode_PreviewTextInput(
            object sender,
            TextCompositionEventArgs e)
        {
            foreach (char character in e.Text)
            {
                if (!char.IsDigit(
                    character))
                {
                    e.Handled =
                        true;

                    return;
                }
            }
        }


        // =====================================================
        // CODE CHANGED
        // =====================================================

        private void TxtCode_TextChanged(
            object sender,
            System.Windows.Controls.TextChangedEventArgs e)
        {
            /*
             * Ніякого автоматичного HTTP-запиту.
             * Просто прибираємо попередню помилку,
             * коли користувач починає вводити новий код.
             */
            if (!_requestInProgress)
            {
                TxtStatus.Text =
                    string.Empty;
            }
        }


        // =====================================================
        // ENTER
        // =====================================================

        private async void TxtCode_KeyDown(
            object sender,
            KeyEventArgs e)
        {
            if (e.Key ==
                Key.Enter)
            {
                e.Handled =
                    true;

                await VerifyAsync();
            }
        }


        // =====================================================
        // BACK / CANCEL
        // =====================================================

        private void BtnCancel_Click(
            object sender,
            RoutedEventArgs e)
        {
            DialogResult =
                false;
        }


        // =====================================================
        // UI STATE
        // =====================================================

        private void SetBusy(
            bool busy)
        {
            _requestInProgress =
                busy;

            TxtCode.IsEnabled =
                !busy;

            BtnVerify.IsEnabled =
                !busy;

            BtnResend.IsEnabled =
                !busy;


            BtnVerify.Content =
                busy
                    ? "Перевірка..."
                    : "Підтвердити код";
        }


        private void ShowStatus(
            string message)
        {
            TxtStatus.Foreground =
                System.Windows.Media.Brushes.Goldenrod;

            TxtStatus.Text =
                message;
        }


        private void ShowSuccess(
            string message)
        {
            TxtStatus.Foreground =
                System.Windows.Media.Brushes.LightGreen;

            TxtStatus.Text =
                message;
        }


        private void ShowError(
            string message)
        {
            TxtStatus.Foreground =
                System.Windows.Media.Brushes.IndianRed;

            TxtStatus.Text =
                message;
        }
    }
}