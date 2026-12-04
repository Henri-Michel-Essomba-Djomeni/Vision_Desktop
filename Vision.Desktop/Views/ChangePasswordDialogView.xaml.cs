using System.Windows;
using System.Windows.Controls;
using Vision.Desktop.ViewModels;

namespace Vision.Desktop.Views;

public partial class ChangePasswordDialogView : UserControl
{
    public ChangePasswordDialogView() => InitializeComponent();

    private async void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is ChangePasswordDialogViewModel vm)
            await vm.SubmitAsync(NewPasswordBox.Password, ConfirmPasswordBox.Password);
    }
}
