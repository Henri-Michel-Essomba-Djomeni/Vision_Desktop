using System.Windows;
using Vision.Desktop.Services;

namespace Vision.Desktop.Views;

public partial class DialogWindow : Window
{
    public DialogWindow()
    {
        InitializeComponent();
        WindowThemeService.Apply(this);
    }
}
