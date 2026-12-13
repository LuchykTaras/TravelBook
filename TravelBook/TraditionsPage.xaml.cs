using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TravelBook.Logic;
using TravelBook.Models;
using TravelBook.Services;

namespace TravelBook.UI
{
    public partial class TraditionsPage : Page
    {
        private readonly TraditionService _traditionService;

        private readonly TraditionsApiService
            _traditionsApiService;

        private List<Tradition> _allTraditions;

        public TraditionsPage()
        {
            InitializeComponent();


            _traditionService =
                new TraditionService();


            _traditionsApiService =
                new TraditionsApiService();


            _allTraditions =
                new List<Tradition>();
        }

        // Викликається при завантаженні сторінки
        private async void Page_Loaded(
    object sender,
    RoutedEventArgs e)
        {
            var authorized =
                await VerifyProtectedApiAccessAsync();


            if (!authorized)
            {
                return;
            }


            /*
             * Дані самої сторінки поки залишаються
             * локальними на конкретному ПК.
             */
            RefreshData();
        }

        // =====================================================
// ПЕРЕВІРКА ЗАХИЩЕНОГО TRADITIONS API
// =====================================================

private async Task<bool>
    VerifyProtectedApiAccessAsync()
{
    // =================================================
    // 1. ПЕРЕВІРЯЄМО ACCESS TOKEN У ПАМ'ЯТІ
    // =================================================

    if (!App.AuthSession.IsAuthenticated
        ||
        string.IsNullOrWhiteSpace(
            App.AuthSession.AccessToken))
    {
        MessageBox.Show(
            "Сесію авторизації не знайдено."
            + Environment.NewLine
            + Environment.NewLine
            + "Увійдіть через BEST-пошту ще раз.",
            "TravelBook",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);


        NavigationService?.Navigate(
            new CitiesPage());


        return false;
    }


    // =================================================
    // 2. ВИКЛИКАЄМО ЗАХИЩЕНИЙ SERVER ENDPOINT
    // =================================================

    var result =
        await _traditionsApiService
            .GetTraditionsAsync(
                App.AuthSession.AccessToken);


    // =================================================
    // 3. JWT ПРИЙНЯТО
    // =================================================

    if (result.IsSuccess
        &&
        result.Data != null)
    {
        System.Diagnostics.Debug.WriteLine(
            "TravelBook TRADITIONS API: "
            + "authorization OK. "
            + "Server count = "
            + result.Data.Count);


        return true;
    }


    // =================================================
    // 4. JWT ВІДХИЛЕНО
    // =================================================

    if (result.StatusCode ==
        System.Net.HttpStatusCode.Unauthorized)
    {
        /*
         * Тут очищаємо тільки access-session у пам'яті.
         *
         * Локальний refresh token НЕ видаляємо.
         * MainWindow зможе спробувати refresh
         * при наступному вході у «Традиції».
         */

        App.AuthSession.Clear();


        MessageBox.Show(
            "Сервер відхилив поточний access token."
            + Environment.NewLine
            + Environment.NewLine
            + "Натисніть «Традиції» ще раз — "
            + "TravelBook спробує відновити сесію.",
            "TravelBook",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);


        NavigationService?.Navigate(
            new CitiesPage());


        return false;
    }


    // =================================================
    // 5. API ТИМЧАСОВО НЕДОСТУПНИЙ
    // =================================================

    MessageBox.Show(
        "Не вдалося перевірити доступ "
        + "до розділу «Традиції»."
        + Environment.NewLine
        + Environment.NewLine
        + (
            result.ErrorMessage
            ?? "TravelBook API зараз недоступний."
        )
        + Environment.NewLine
        + Environment.NewLine
        + "Локальні дані не видалені.",
        "TravelBook",
        MessageBoxButton.OK,
        MessageBoxImage.Warning);


    NavigationService?.Navigate(
        new CitiesPage());


    return false;
}

        // Оновлення списку з бази даних
        private void RefreshData()
        {
            try
            {
                _allTraditions = _traditionService.GetAllTraditions();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Помилка завантаження традицій: {ex.Message}", "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ApplyFilter()
        {
            string query = TxtSearch.Text.Trim().ToLower();
            List<Tradition> filtered;

            if (string.IsNullOrWhiteSpace(query))
            {
                filtered = _allTraditions;
            }
            else
            {
                filtered = _allTraditions.Where(t =>
                    t.Title.ToLower().Contains(query) ||
                    t.Country.ToLower().Contains(query) ||
                    (t.CityOrVillage != null && t.CityOrVillage.ToLower().Contains(query)) ||
                    t.Description.ToLower().Contains(query)
                ).ToList();
            }

            LstTraditions.ItemsSource = filtered;
            TxtTraditionsCount.Text = $"{filtered.Count} традицій у базі";

            // Показуємо заглушку, якщо порожньо
            EmptyState.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // Пошук в реальному часі
        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilter();
        }

        // Видалення традиції
        private void BtnDeleteTradition_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int id)
            {
                var result = MessageBox.Show("Ви впевнені, що хочете видалити цю традицію?", "Підтвердження", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (result == MessageBoxResult.Yes)
                {
                    _traditionService.DeleteTradition(id);
                    RefreshData();
                }
            }
        }

        // Редагування традиції
        private void BtnEditTradition_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is Tradition tradition)
            {
                var dialog = new AddTraditionDialog(tradition);
                dialog.Owner = Window.GetWindow(this);

                if (dialog.ShowDialog() == true)
                {
                    RefreshData();
                }
            }
        }

        // Поведінка плейсхолдера пошуку
        private void TxtSearch_GotFocus(object sender, RoutedEventArgs e)
        {
            SearchPlaceholder.Visibility = Visibility.Collapsed;
        }

        private void TxtSearch_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtSearch.Text))
            {
                SearchPlaceholder.Visibility = Visibility.Visible;
            }
        }

        // Кнопка відкриття вікна додавання нової традиції (ОСЬ ТУТ МИ ВИПРАВИВ ПОМИЛКУ!)
        private void BtnAddTradition_Click(object sender, RoutedEventArgs e)
        {
            // Створюємо та показуємо наше гарне вікно замість старого повідомлення
            var dialog = new AddTraditionDialog();

            dialog.Owner = Window.GetWindow(this);

            // Якщо користувач успішно зберіг традицію, оновлюємо список на екрані
            if (dialog.ShowDialog() == true)
            {
                RefreshData();
            }
        }


        // =====================================================
        // ВІДЕО — ВІДТВОРИТИ
        // =====================================================

        private void VideoPlay_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is FrameworkElement element
                &&
                element.Tag is MediaElement media)
            {
                media.Play();
            }
        }


        // =====================================================
        // ВІДЕО — ПАУЗА
        // =====================================================

        private void VideoPause_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is FrameworkElement element
                &&
                element.Tag is MediaElement media)
            {
                media.Pause();
            }
        }


        // =====================================================
        // ВІДЕО — СТОП
        // =====================================================

        private void VideoStop_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is FrameworkElement element
                &&
                element.Tag is MediaElement media)
            {
                media.Stop();

                media.Position =
                    TimeSpan.Zero;
            }
        }


        // =====================================================
        // ПЕРШИЙ КАДР ВІДЕО
        // =====================================================

        private async void TraditionVideo_MediaOpened(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is not MediaElement media)
            {
                return;
            }

            try
            {
                /*
                 * Запам'ятовуємо поточну гучність.
                 */
                double oldVolume =
                    media.Volume;

                /*
                 * Щоб при автоматичному створенні preview
                 * не було короткого звуку.
                 */
                media.Volume = 0;

                /*
                 * Переходимо трохи вперед,
                 * щоб не отримати чорний початковий кадр.
                 */
                media.Position =
                    TimeSpan.FromMilliseconds(150);

                /*
                 * На мить запускаємо відео,
                 * щоб MediaElement відмалював кадр.
                 */
                media.Play();

                await Task.Delay(250);

                /*
                 * І одразу ставимо на паузу.
                 */
                media.Pause();

                /*
                 * Повертаємо початкову гучність.
                 */
                media.Volume =
                    oldVolume;
            }
            catch
            {
                /*
                 * Preview не повинен ламати
                 * всю сторінку TraditionsPage.
                 */
            }
        }


        // =====================================================
        // ВІДЕО ЗАКІНЧИЛОСЯ
        // =====================================================

        private void TraditionVideo_MediaEnded(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is MediaElement media)
            {
                media.Stop();

                media.Position =
                    TimeSpan.Zero;
            }
        }


        // =====================================================
        // ПОМИЛКА ВІДТВОРЕННЯ
        // =====================================================

        private void TraditionVideo_MediaFailed(
            object sender,
            ExceptionRoutedEventArgs e)
        {
            MessageBox.Show(
                "Не вдалося відтворити відео.\n\n"
                + e.ErrorException?.Message,
                "TravelBook",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
}