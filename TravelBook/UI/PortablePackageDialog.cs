using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using TravelBook.Services;

namespace TravelBook.UI;

public sealed class PortablePackageDialog : Window
{
    private readonly StackPanel _groups = new();
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) };
    private readonly CheckBox _photos = new() { Content = "Фото вибраних записів", IsChecked = true, Margin = new Thickness(0, 0, 18, 0) };
    private readonly CheckBox _videos = new() { Content = "Відео вибраних традицій", IsChecked = true };
    private readonly Button _export = new() { Content = "Експорт у файл…", MinWidth = 145, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(10, 6, 10, 6) };
    private readonly Button _open = new() { Content = "Відкрити отриманий файл…", MinWidth = 190, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(10, 6, 10, 6) };
    private readonly Button _apply = new() { Content = "Імпортувати вибране", MinWidth = 150, IsEnabled = false, Padding = new Thickness(10, 6, 10, 6) };
    private readonly Button _back = new() { Content = "Мої дані", Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(10, 6, 10, 6) };
    private readonly Button _all = new() { Content = "Вибрати всі без бюджету й витрат", Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button _none = new() { Content = "Зняти всі галочки", Padding = new Thickness(8, 5, 8, 5) };
    private readonly Button _close = new() { Content = "Закрити", Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(8, 0, 0, 0), IsCancel = true };
    private readonly List<(SharedChoice Choice, CheckBox Box)> _choices = new();
    private SharedPackage? _data;
    private string? _source;
    private bool _busy;
    private readonly Guid _userId = App.AuthSession.UserId;
    private readonly Guid _sessionId = App.AuthSession.SessionId;
    private bool _authorized => App.AuthSession.IsAuthenticated && App.AuthSession.UserId == _userId && App.AuthSession.SessionId == _sessionId && App.AuthSession.AccessTokenExpiresAtUtc > DateTime.UtcNow;

    public PortablePackageDialog()
    {
        Title = "TravelBook — обмін даними";
        Width = 810; Height = 650; MinWidth = 680; MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var root = new DockPanel { Margin = new Thickness(20) };
        Content = root;
        var top = new StackPanel(); DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
        top.Children.Add(new TextBlock { Text = "Поділіться своєю історією", FontSize = 23, FontWeight = FontWeights.SemiBold });
        top.Children.Add(new TextBlock { Text = "Оберіть конкретні записи. Для пам’яток і маршрутів автоматично додаються тільки необхідні назви та країни населених пунктів. Паролі, токени, пошта та бази даних не передаються.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 12) });
        var commands = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) }; top.Children.Add(commands);
        commands.Children.Add(_back); commands.Children.Add(_open);
        commands.Children.Add(_all); commands.Children.Add(_none);
        var media = new WrapPanel(); media.Children.Add(_photos); media.Children.Add(_videos); top.Children.Add(media);
        top.Children.Add(_status);
        var footer = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
        footer.Children.Add(_export); footer.Children.Add(_apply);
        footer.Children.Add(_close);
        root.Children.Add(new ScrollViewer { Content = _groups, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        _all.Click += (_, _) => { if (!_busy) SetAll(includeNonFinancial: true); };
        _none.Click += (_, _) => { if (!_busy) SetAll(includeNonFinancial: false); };
        _back.Click += async (_, _) => await LoadMineAsync();
        _open.Click += async (_, _) => await OpenAsync();
        _export.Click += async (_, _) => await ExportAsync();
        _apply.Click += async (_, _) => await ImportAsync();
        Loaded += async (_, _) => await LoadMineAsync();
        Closing += (_, e) => { if (_busy) e.Cancel = true; };
        UpdateButtons();
    }

    private readonly List<Action> _updateGroups = new();
    private bool _bulkSelection;
    private void SetAll(bool includeNonFinancial)
    {
        _bulkSelection = true;
        try
        {
            foreach (var item in _choices) item.Box.IsChecked = includeNonFinancial && item.Choice.Group != "Бюджет" && item.Choice.Group != "Витрати";
        }
        finally { _bulkSelection = false; }
        foreach (var update in _updateGroups) update();
    }

    private void ShowChoices(SharedPackage data, string? source)
    {
        var choices = PortablePackageService.Choices(data);
        _data = data; _source = source;
        _groups.Children.Clear(); _choices.Clear(); _updateGroups.Clear();
        foreach (var group in choices.GroupBy(x => x.Group))
        {
            var panel = new StackPanel { Margin = new Thickness(8) };
            var boxes = new List<CheckBox>();
            var selectGroup = new CheckBox { Content = $"Усі: {group.Key} ({group.Count()})", FontWeight = FontWeights.SemiBold, IsThreeState = false, IsChecked = false, Margin = new Thickness(0, 0, 0, 7) };
            panel.Children.Add(selectGroup);
            foreach (var item in group)
            {
                var check = new CheckBox { Content = new TextBlock { Text = item.Label, TextWrapping = TextWrapping.Wrap }, Margin = new Thickness(18, 3, 0, 3) };
                boxes.Add(check); _choices.Add((item, check)); panel.Children.Add(check);
            }
            bool updating = false;
            void SetGroup(bool value)
            {
                if (updating) return;
                updating = true;
                foreach (var box in boxes) box.IsChecked = value;
                updating = false;
            }
            void UpdateGroup()
            {
                if (updating || _bulkSelection) return;
                updating = true;
                selectGroup.IsChecked = boxes.All(b => b.IsChecked == true) ? true : boxes.All(b => b.IsChecked == false) ? false : null;
                updating = false;
            }
            selectGroup.Checked += (_, _) => SetGroup(true);
            selectGroup.Unchecked += (_, _) => SetGroup(false);
            foreach (var box in boxes) { box.Checked += (_, _) => UpdateGroup(); box.Unchecked += (_, _) => UpdateGroup(); }
            _updateGroups.Add(UpdateGroup);
            _groups.Children.Add(new GroupBox { Header = group.Key, Content = panel, Margin = new Thickness(0, 0, 0, 8) });
        }
        _status.Text = source == null ? $"Мої дані: {choices.Count} записів. Позначте потрібні для експорту." : $"Отриманий файл: {System.IO.Path.GetFileName(source)} — {choices.Count} записів. Позначте потрібні для імпорту.";
        UpdateButtons();
    }

    private async Task LoadMineAsync()
    {
        await RunAsync(async () => ShowChoices(await Task.Run(PortablePackageService.LoadLocal), null));
    }
    private async Task OpenAsync()
    {
        if (_busy) return;
        var dialog = new OpenFileDialog { Filter = "Пакет TravelBook (*.travelbook)|*.travelbook", CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog(this) != true) return;
        string path = dialog.FileName;
        await RunAsync(async () => ShowChoices(await Task.Run(() => PortablePackageService.Preview(path)), path));
    }
    private HashSet<string> Selected() => _choices.Where(x => x.Box.IsChecked == true).Select(x => x.Choice.Key).ToHashSet(StringComparer.Ordinal);
    private async Task ExportAsync()
    {
        if (_busy || _data == null || _source != null) return;
        var selected = Selected(); if (selected.Count == 0) { Inform("Позначте хоча б один запис."); return; }
        if (_choices.Any(x => selected.Contains(x.Choice.Key) && (x.Choice.Group == "Бюджет" || x.Choice.Group == "Витрати")) && MessageBox.Show(this, "Ви вибрали фінансові дані. Одержувач зможе їх прочитати. Продовжити?", "TravelBook", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        var dialog = new SaveFileDialog { Filter = "Пакет TravelBook (*.travelbook)|*.travelbook", AddExtension = true, DefaultExt = ".travelbook", FileName = $"TravelBook-{DateTime.Now:yyyy-MM-dd}.travelbook", OverwritePrompt = true };
        if (dialog.ShowDialog(this) != true) return;
        var data = _data; var path = dialog.FileName; bool photos = _photos.IsChecked == true, videos = _videos.IsChecked == true;
        await RunAsync(async () => { await Task.Run(() => PortablePackageService.Export(path, data, selected, photos, videos)); Inform("Пакет створено. Надішліть файл іншому користувачеві TravelBook. Файл не зашифрований."); });
    }
    private async Task ImportAsync()
    {
        if (_busy || _source == null || _data == null) return;
        var selected = Selected(); if (selected.Count == 0) { Inform("Позначте хоча б один запис."); return; }
        string note = "Вибрані дані будуть додані до локальної бази. Наявні записи не видаляються. Ідентичні повторні імпорти пропускаються.";
        if (selected.Contains("budget")) note += "\n\nОбрана сума бюджету буде додана до вашої поточної суми.";
        if (MessageBox.Show(this, note + "\n\nПродовжити?", "TravelBook", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var data = _data; var source = _source; bool photos = _photos.IsChecked == true, videos = _videos.IsChecked == true;
        await RunAsync(async () =>
        {
            var r = await Task.Run(() => PortablePackageService.Import(source, data, selected, photos, videos));
            Inform($"Додано: традицій — {r.Traditions}, населених пунктів — {r.Cities}, пам’яток — {r.Landmarks}, маршрутів — {r.Routes}, витрат — {r.Expenses}.\nБюджет: {(r.BudgetAdded ? "додано" : "не змінено")}. Пропущено повторів: {r.Skipped}.");
            // Import is already committed. A refresh failure must not be reported as a failed import.
            _source = null; _data = null; _groups.Children.Clear(); _choices.Clear(); _updateGroups.Clear();
            try { ShowChoices(await Task.Run(PortablePackageService.LoadLocal), null); }
            catch (Exception ex) { _status.Text = "Імпорт завершено. Не вдалося оновити список: " + ex.Message + " Натисніть «Мої дані»."; }
        });
    }
    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        if (!_authorized) { Inform("Сесія завершилась. Відкрийте розділ «Традиції» повторно."); return; }
        _busy = true; UpdateButtons();
        var old = _status.Text; _status.Text = "Обробка даних…";
        try { await action(); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Не вдалося виконати обмін", MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { _busy = false; if (_status.Text == "Обробка даних…") _status.Text = old; UpdateButtons(); }
    }
    private void UpdateButtons()
    {
        _groups.IsEnabled = !_busy; _photos.IsEnabled = !_busy; _videos.IsEnabled = !_busy;
        _open.IsEnabled = !_busy; _back.IsEnabled = !_busy; _export.IsEnabled = !_busy && _data != null && _source == null; _apply.IsEnabled = !_busy && _data != null && _source != null;
        _all.IsEnabled = !_busy && _choices.Count > 0; _none.IsEnabled = !_busy && _choices.Count > 0; _close.IsEnabled = !_busy;
    }
    private void Inform(string message) => MessageBox.Show(this, message, "TravelBook", MessageBoxButton.OK, MessageBoxImage.Information);
}
