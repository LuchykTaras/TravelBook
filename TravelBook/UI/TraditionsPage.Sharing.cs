using System.Windows;
using System.Windows.Controls;

namespace TravelBook.UI;

public partial class TraditionsPage
{
    private async void BtnSharePackage_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || !button.IsEnabled) return;
        button.IsEnabled = false;
        try
        {
            var userId = App.AuthSession.UserId;
            var sessionId = App.AuthSession.SessionId;
            if (!await VerifyProtectedApiAccessAsync()) return;
            if (!IsLoaded || !App.AuthSession.IsAuthenticated || App.AuthSession.UserId != userId || App.AuthSession.SessionId != sessionId || App.AuthSession.AccessTokenExpiresAtUtc <= DateTime.UtcNow) return;
            var owner = Window.GetWindow(this);
            if (owner == null) return;
            var dialog = new PortablePackageDialog { Owner = owner };
            dialog.ShowDialog();
            RefreshData();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не вдалося відкрити обмін даними: " + ex.Message, "TravelBook", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { button.IsEnabled = true; }
    }
}
