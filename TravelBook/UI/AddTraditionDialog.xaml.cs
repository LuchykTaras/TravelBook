using ImageMagick;
using Microsoft.Win32;
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using TravelBook.Logic;
using TravelBook.Models;
using TravelBook.Services;

namespace TravelBook.UI
{
    public partial class AddTraditionDialog : Window
    {
        private readonly TraditionService _traditionService;

        private readonly TraditionsApiService
            _traditionsApiService = new();

        /*
         * Тут зберігаються ТІЛЬКИ нові файли,
         * які користувач вибрав через діалог.
         *
         * Існуючі ImagePath / VideoPath при редагуванні
         * залишаються у _editingTradition.
         */
        private string _selectedImageSourcePath =
            string.Empty;

        private string _selectedVideoSourcePath =
            string.Empty;

        private readonly Tradition? _editingTradition;


        // =====================================================
        // ADD
        // =====================================================

        public AddTraditionDialog()
        {
            InitializeComponent();

            _traditionService =
                new TraditionService();
        }


        // =====================================================
        // EDIT
        // =====================================================

        public AddTraditionDialog(
            Tradition tradition)
            : this()
        {
            _editingTradition =
                tradition;

            TxtTitle.Text =
                tradition.Title;

            TxtCountry.Text =
                tradition.Country;

            TxtCityOrVillage.Text =
                tradition.CityOrVillage;

            TxtDescription.Text =
                tradition.Description;


            // Категорія
            foreach (ComboBoxItem item
                     in CmbCategory.Items)
            {
                if (item.Content?.ToString()
                    == tradition.Category)
                {
                    CmbCategory.SelectedItem =
                        item;

                    break;
                }
            }


            // =================================================
            // ІСНУЮЧЕ ФОТО
            // =================================================

            if (!string.IsNullOrWhiteSpace(
                    tradition.ImagePath))
            {
                TxtSelectedImageFile.Text =
                    Path.GetFileName(
                        tradition.ImagePath);

                string? existingImagePath =
                    MediaImportService
                        .ResolveStoredPath(
                            tradition.ImagePath);

                if (!string.IsNullOrWhiteSpace(
                        existingImagePath)
                    &&
                    File.Exists(existingImagePath))
                {
                    SetImagePreview(
                        existingImagePath);
                }
            }


            // =================================================
            // ІСНУЮЧЕ ВІДЕО
            // =================================================

            if (!string.IsNullOrWhiteSpace(
                    tradition.VideoPath))
            {
                TxtSelectedVideoFile.Text =
                    Path.GetFileName(
                        tradition.VideoPath);
            }
        }


        // =====================================================
        // SELECT IMAGE
        // =====================================================

        private void BtnSelectImage_Click(
            object sender,
            RoutedEventArgs e)
        {
            var openFileDialog =
                new OpenFileDialog
                {
                    Title =
                        "Оберіть фотографію для традиції",

                    Filter =
                        "Зображення|" +
                        "*.jpg;*.jpeg;*.png;*.bmp;*.gif;" +
                        "*.tif;*.tiff;*.ico;*.webp;" +
                        "*.heic;*.heif;*.avif|" +
                        "Усі файли|*.*",

                    CheckFileExists = true,
                    Multiselect = false
                };


            if (openFileDialog.ShowDialog()
                != true)
            {
                return;
            }


            var fileInfo =
                new FileInfo(
                    openFileDialog.FileName);


            if (fileInfo.Length >
                MediaImportService.MaxImageBytes)
            {
                MessageBox.Show(
                    "Фотографія завелика.\n\n" +
                    "Максимальний розмір — 50 MB.",
                    "TravelBook",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }


            _selectedImageSourcePath =
                openFileDialog.FileName;


            TxtSelectedImageFile.Text =
                Path.GetFileName(
                    openFileDialog.FileName);


            /*
             * Прев'ю.
             *
             * JPG/PNG та інші WPF відкриє напряму.
             * WEBP/AVIF/HEIC пробуємо прочитати
             * через Magick.NET.
             */
            SetImagePreview(
                openFileDialog.FileName);
        }


        // =====================================================
        // SELECT VIDEO
        // =====================================================

        private void BtnSelectVideo_Click(
            object sender,
            RoutedEventArgs e)
        {
            var openFileDialog =
                new OpenFileDialog
                {
                    Title =
                        "Оберіть відео для традиції",

                    Filter =
                        "Відео|" +
                        "*.mp4;*.m4v;*.mov;*.mkv;*.avi;" +
                        "*.wmv;*.webm;*.mpg;*.mpeg;" +
                        "*.ts;*.mts;*.m2ts;*.3gp;" +
                        "*.flv;*.ogv|" +
                        "Усі файли|*.*",

                    CheckFileExists = true,
                    Multiselect = false
                };


            if (openFileDialog.ShowDialog()
                != true)
            {
                return;
            }


            var fileInfo =
                new FileInfo(
                    openFileDialog.FileName);


            if (fileInfo.Length >
                MediaImportService.MaxVideoBytes)
            {
                MessageBox.Show(
                    "Відео завелике.\n\n" +
                    "Максимальний розмір — 500 MB.",
                    "TravelBook",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }


            _selectedVideoSourcePath =
                openFileDialog.FileName;


            TxtSelectedVideoFile.Text =
                Path.GetFileName(
                    openFileDialog.FileName);
        }


        // =====================================================
        // SAVE
        // =====================================================

        private async void BtnSave_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(
                TxtTitle.Text))
            {
                MessageBox.Show(
                    "Будь ласка, введіть назву традиції.",
                    "Попередження",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }


            if (string.IsNullOrWhiteSpace(
                TxtCountry.Text))
            {
                MessageBox.Show(
                    "Будь ласка, вкажіть країну.",
                    "Попередження",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }


            if (string.IsNullOrWhiteSpace(
                TxtDescription.Text))
            {
                MessageBox.Show(
                    "Будь ласка, додайте хоча б короткий опис.",
                    "Попередження",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }


            /*
             * При редагуванні спочатку залишаємо
             * існуючі шляхи.
             */
            string? finalImagePath =
                _editingTradition?.ImagePath;

            string? finalVideoPath =
                _editingTradition?.VideoPath;


            /*
             * Потрібно для cleanup,
             * якщо БД не збереже запис.
             */
            string? importedImagePath =
                null;

            string? importedVideoPath =
                null;


            try
            {
                BtnSave.IsEnabled =
                    false;

                BtnSave.Content =
                    "Збереження...";


                /*
                 * НОВІ традиції спочатку створюємо на сервері.
                 * Якщо сервер відмовив — локально не зберігаємо.
                 */
                if (_editingTradition == null)
                {
                    var createdOnServer =
                        await CreateOnServerAsync();

                    if (!createdOnServer)
                    {
                        return;
                    }
                }


                // =============================================
                // IMAGE
                // =============================================

                if (!string.IsNullOrWhiteSpace(
                    _selectedImageSourcePath))
                {
                    importedImagePath =
                        await MediaImportService
                            .ImportImageAsync(
                                _selectedImageSourcePath);

                    finalImagePath =
                        importedImagePath;
                }


                // =============================================
                // VIDEO
                // =============================================

                if (!string.IsNullOrWhiteSpace(
                    _selectedVideoSourcePath))
                {
                    importedVideoPath =
                        await MediaImportService
                            .ImportVideoAsync(
                                _selectedVideoSourcePath);

                    finalVideoPath =
                        importedVideoPath;
                }


                string selectedCategory =
                    (CmbCategory.SelectedItem
                        as ComboBoxItem)
                    ?.Content
                    ?.ToString()
                    ?? "Загальна";


                var tradition =
                    new Tradition
                    {
                        Id =
                            _editingTradition?.Id
                            ?? 0,

                        Title =
                            TxtTitle.Text.Trim(),

                        Country =
                            TxtCountry.Text.Trim(),

                        CityOrVillage =
                            string.IsNullOrWhiteSpace(
                                TxtCityOrVillage.Text)
                                ? null
                                : TxtCityOrVillage.Text.Trim(),

                        Category =
                            selectedCategory,

                        Description =
                            TxtDescription.Text.Trim(),

                        ImagePath =
                            finalImagePath,

                        VideoPath =
                            finalVideoPath
                    };


                // =============================================
                // DATABASE
                // =============================================

                if (_editingTradition != null)
                {
                    _traditionService
                        .UpdateTradition(
                            tradition);
                }
                else
                {
                    _traditionService
                        .AddTradition(
                            tradition);
                }


                DialogResult =
                    true;

                Close();
            }
            catch (Exception ex)
            {
                /*
                 * Якщо файл уже був імпортований,
                 * але БД не збереглася —
                 * прибираємо новостворені файли.
                 */

                if (!string.IsNullOrWhiteSpace(
                    importedImagePath))
                {
                    MediaImportService
                        .DeleteStoredFile(
                            importedImagePath);
                }


                if (!string.IsNullOrWhiteSpace(
                    importedVideoPath))
                {
                    MediaImportService
                        .DeleteStoredFile(
                            importedVideoPath);
                }


                MessageBox.Show(
                    "Не вдалося зберегти традицію.\n\n"
                    + ex.Message,
                    "Помилка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                /*
                 * Якщо вікно не закрилося через успіх.
                 */
                if (IsVisible)
                {
                    BtnSave.IsEnabled =
                        true;

                    BtnSave.Content =
                        "Зберегти";
                }
            }
        }


        // =====================================================
        // CREATE ON SERVER (крок 7.5)
        // =====================================================

        private async Task<bool> CreateOnServerAsync()
        {
            if (!App.AuthSession.IsAuthenticated
                || App.AuthSession.AccessTokenExpiresAtUtc
                    <= DateTime.UtcNow.AddSeconds(30))
            {
                MessageBox.Show(
                    "Сесія авторизації закінчилась."
                    + Environment.NewLine
                    + Environment.NewLine
                    + "Закрийте це вікно й відкрийте «Традиції» ще раз.",
                    "TravelBook",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return false;
            }

            string category =
                (CmbCategory.SelectedItem as ComboBoxItem)
                ?.Content?.ToString()
                ?? "Загальна";

            var payload = new CreateTraditionRequest
            {
                Title = TxtTitle.Text.Trim(),
                Description = TxtDescription.Text.Trim(),
                Country = TxtCountry.Text.Trim(),
                CityOrVillage =
                    string.IsNullOrWhiteSpace(
                        TxtCityOrVillage.Text)
                        ? null
                        : TxtCityOrVillage.Text.Trim(),
                Category = category,
                ImageUrl = null   // фото — крок 8
            };

            var result =
                await _traditionsApiService
                    .CreateTraditionAsync(
                        App.AuthSession.AccessToken,
                        payload);

            if (result.IsSuccess)
            {
                System.Diagnostics.Debug.WriteLine(
                    "TravelBook API: tradition created, server id = "
                    + result.Tradition?.Id);

                return true;
            }

            if (result.StatusCode ==
                System.Net.HttpStatusCode.Unauthorized)
            {
                App.AuthSession.Clear();
            }

            MessageBox.Show(
                "Не вдалося створити традицію на сервері."
                + Environment.NewLine
                + Environment.NewLine
                + result.ErrorMessage
                + Environment.NewLine
                + Environment.NewLine
                + "Локально нічого не збережено.",
                "TravelBook",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            return false;
        }


        // =====================================================
        // IMAGE PREVIEW
        // =====================================================

        private void SetImagePreview(
            string filePath)
        {
            /*
             * Спочатку пробуємо стандартний WPF.
             */
            try
            {
                ImgPreview.Source =
                    LoadBitmapWithoutLock(
                        filePath);

                return;
            }
            catch
            {
                // WEBP / AVIF / HEIC можуть сюди потрапити.
            }


            /*
             * Якщо WPF не відкрив —
             * пробуємо через Magick.NET.
             */
            try
            {
                using var image =
                    new MagickImage(
                        filePath);

                image.AutoOrient();

                image.Format =
                    MagickFormat.Png;


                using var stream =
                    new MemoryStream();


                image.Write(
                    stream);

                stream.Position =
                    0;


                var bitmap =
                    new BitmapImage();


                bitmap.BeginInit();

                bitmap.CacheOption =
                    BitmapCacheOption.OnLoad;

                bitmap.StreamSource =
                    stream;

                bitmap.EndInit();

                bitmap.Freeze();


                ImgPreview.Source =
                    bitmap;
            }
            catch
            {
                ImgPreview.Source =
                    null;

                MessageBox.Show(
                    "Не вдалося створити попередній перегляд.\n\n" +
                    "Файл може бути пошкоджений або формат " +
                    "не підтримується.",
                    "TravelBook",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }


        private static BitmapImage
            LoadBitmapWithoutLock(
                string filePath)
        {
            using FileStream stream =
                new FileStream(
                    filePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read);


            var bitmap =
                new BitmapImage();


            bitmap.BeginInit();

            bitmap.CacheOption =
                BitmapCacheOption.OnLoad;

            bitmap.StreamSource =
                stream;

            bitmap.EndInit();

            bitmap.Freeze();


            return bitmap;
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

            Close();
        }
    }
}