using System.Windows;
using Vision.Desktop.ViewModels;

namespace Vision.Desktop;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        // Ctrl+K : focus sur la recherche globale
        viewModel.FocusSearchRequested += (_, _) => { GlobalSearch.Focus(); GlobalSearch.SelectAll(); };
    }
}
