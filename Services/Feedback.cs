using Libero.Views;
using System.Windows;

namespace Libero.Services;

public static class Feedback
{
    public static event Action<string>? Toast;
    public static void Show(string text) => Toast?.Invoke(text);
    public static bool Confirm(string text, string title) =>
        new ConfirmWindow(title, text) { Owner = Application.Current.MainWindow }.ShowDialog() == true;
}
