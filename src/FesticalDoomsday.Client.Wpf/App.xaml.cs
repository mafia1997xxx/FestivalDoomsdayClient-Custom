using System.Windows;

namespace FesticalDoomsday.Client.Wpf;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += (_, eventArgs) =>
        {
            if (eventArgs.Exception is not InvalidOperationException exception ||
                !exception.Message.Contains("Invalid Arrange rectangle", StringComparison.OrdinalIgnoreCase))
                return;

            Console.Error.WriteLine($"Handled known WPF layout exception to keep the UI alive: {exception}");
            eventArgs.Handled = true;
        };
    }
}
