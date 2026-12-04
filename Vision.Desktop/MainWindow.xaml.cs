using System.Windows;
using Vision.Desktop.Services;
using Vision.Desktop.ViewModels;

namespace Vision.Desktop;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        WindowThemeService.Apply(this);
        DataContext = viewModel;
        // Ctrl+K : focus sur la recherche globale
        viewModel.FocusSearchRequested += (_, _) => { GlobalSearch.Focus(); GlobalSearch.SelectAll(); };
    }
}
