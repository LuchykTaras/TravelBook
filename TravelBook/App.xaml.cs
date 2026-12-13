using System.Windows;
using TravelBook.LocalData;
using TravelBook.Services;

namespace TravelBook
{
    public partial class App : Application
    {

    public static AuthSessionState AuthSession { get; } =
      new AuthSessionState();

        protected override void OnStartup(
            StartupEventArgs e)
        {
            base.OnStartup(e);

            try
            {
                LocalDatabaseInitializer.Initialize();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Не вдалося підготувати локальну базу даних."
                    + Environment.NewLine
                    + Environment.NewLine
                    + ex.Message,
                    "TravelBook",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                Shutdown();
            }
        }
    }
}