using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Vision.Desktop.ViewModels;

namespace Vision.Desktop.Views;

public partial class UsersView : UserControl
{
    public UsersView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    // PasswordBox non liable : on pousse la saisie vers le ViewModel,
    // et on vide le champ quand le ViewModel efface la valeur apres usage.
    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is UsersViewModel oldVm)
            oldVm.PropertyChanged -= OnViewModelPropertyChanged;
        if (e.NewValue is UsersViewModel newVm)
            newVm.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (DataContext is not UsersViewModel vm) return;
        if (e.PropertyName == nameof(UsersViewModel.NewPassword) && string.IsNullOrEmpty(vm.NewPassword))
            NewPasswordBox.Clear();
        else if (e.PropertyName == nameof(UsersViewModel.ResetPassword) && string.IsNullOrEmpty(vm.ResetPassword))
            ResetPasswordBox.Clear();
    }

    private void OnNewPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is UsersViewModel vm) vm.NewPassword = NewPasswordBox.Password;
    }

    private void OnResetPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is UsersViewModel vm) vm.ResetPassword = ResetPasswordBox.Password;
    }
}
