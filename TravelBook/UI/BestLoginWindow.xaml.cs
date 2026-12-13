using System.Windows;
using System.Windows.Input;
using TravelBook.Services;

namespace TravelBook.UI
{
    public partial class BestLoginWindow : Window
    {
        private readonly AuthApiService _authApiService;

        private bool _requestInProgress;


        public BestLoginWindow()
        {
            InitializeComponent();

            _authApiService =
                new AuthApiService();

            Loaded +=
                BestLoginWindow_Loaded;
        }


        // =====================================================
        // EMAIL, ЯКИЙ УСПІШНО ОТРИМАВ OTP
        // =====================================================

     public string Email { get; private set; } =
        string.Empty;


        public Guid UserId { get; private set; }


        public Guid SessionId { get; private set; }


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

        private void BestLoginWindow_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            TxtEmail.Focus();
        }


        // =====================================================
        // SEND OTP
        // =====================================================

        private async void BtnSendCode_Click(
            object sender,
            RoutedEventArgs e)
        {
            await SendCodeAsync();
        }


        private async Task SendCodeAsync()
        {
            if (_requestInProgress)
            {
                return;
            }


            string email =
                TxtEmail.Text
                    .Trim()
                    .ToLowerInvariant();


            // ---------------------------------------------
            // BASIC VALIDATION
            // ---------------------------------------------

            if (string.IsNullOrWhiteSpace(
                email))
            {
                ShowError(
                    "Введіть BEST email.");

                TxtEmail.Focus();

                return;
            }


            if (!email.EndsWith(
                "@best-eu.org",
                StringComparison.OrdinalIgnoreCase))
            {
                ShowError(
                    "Доступ дозволено лише для адрес @best-eu.org.");

                TxtEmail.Focus();

                return;
            }


            int atIndex =
                email.IndexOf('@');


            if (atIndex <= 0)
            {
                ShowError(
                    "Введіть коректну BEST email-адресу.");

                TxtEmail.Focus();

                return;
            }


            // ---------------------------------------------
            // REQUEST
            // ---------------------------------------------

            try
            {
                SetBusy(true);

                TxtStatus.Foreground =
                    System.Windows.Media.Brushes.Goldenrod;

                TxtStatus.Text =
                    "Надсилаємо код підтвердження...";


                var result =
                    await _authApiService
                        .RequestCodeAsync(
                            email);


                if (!result.IsSuccess ||
                    result.Data == null)
                {
                    ShowError(
                        result.ErrorMessage
                        ?? "Не вдалося надіслати код.");

                    return;
                }


                Email =
    result.Data.Email;


                TxtStatus.Foreground =
                    System.Windows.Media.Brushes.LightGreen;

                TxtStatus.Text =
                    result.Data.Message;


                // =====================================================
                // OPEN OTP WINDOW
                // =====================================================

                var otpWindow =
                    new OtpVerificationWindow(
                        Email);

                otpWindow.Owner =
                    this;


                bool? otpResult =
                    otpWindow.ShowDialog();


                if (otpResult != true)
                {
                    TxtStatus.Foreground =
                        System.Windows.Media.Brushes.Goldenrod;

                    TxtStatus.Text =
                        "Введення коду скасовано.";

                    return;
                }


                // =====================================================
                // COPY AUTH RESULT
                // =====================================================

                UserId =
                    otpWindow.UserId;

                SessionId =
                    otpWindow.SessionId;

                AccessToken =
                    otpWindow.AccessToken;

                AccessTokenExpiresAtUtc =
                    otpWindow.AccessTokenExpiresAtUtc;


                DialogResult =
                    true;
            }
            catch (Exception exception)
            {
                ShowError(
                    "Не вдалося звернутися до TravelBook API."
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
        // ENTER KEY
        // =====================================================

        private async void TxtEmail_KeyDown(
            object sender,
            KeyEventArgs e)
        {
            if (e.Key ==
                Key.Enter)
            {
                e.Handled =
                    true;

                await SendCodeAsync();
            }
        }


        // =====================================================
        // PLACEHOLDER
        // =====================================================

        private void TxtEmail_TextChanged(
            object sender,
            System.Windows.Controls.TextChangedEventArgs e)
        {
            EmailPlaceholder.Visibility =
                string.IsNullOrWhiteSpace(
                    TxtEmail.Text)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }


        // =====================================================
        // CANCEL
        // =====================================================

        private void BtnCancel_Click(
            object sender,
            RoutedEventArgs e)
        {
            DialogResult =
                false;
        }


        // =====================================================
        // UI HELPERS
        // =====================================================

        private void SetBusy(
            bool busy)
        {
            _requestInProgress =
                busy;

            BtnSendCode.IsEnabled =
                !busy;

            TxtEmail.IsEnabled =
                !busy;

            BtnSendCode.Content =
                busy
                    ? "Надсилання..."
                    : "Надіслати код";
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