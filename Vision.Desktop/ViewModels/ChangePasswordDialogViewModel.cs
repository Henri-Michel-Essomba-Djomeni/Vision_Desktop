using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;

namespace Vision.Desktop.ViewModels;

public partial class ChangePasswordDialogViewModel : ViewModelBase
{
    private readonly IAuthService _auth;
    private Guid _userId;
    private string _oldPassword = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = "";
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public ChangePasswordDialogViewModel(IAuthService auth)
    {
        _auth = auth;
        Title = "Changer le mot de passe";
    }

    public override Task InitializeAsync(object? parameter)
    {
        if (parameter is ValueTuple<Guid, string> p)
        {
            _userId = p.Item1;
            _oldPassword = p.Item2;
        }
        return Task.CompletedTask;
    }

    public async Task<bool> SubmitAsync(string newPassword, string confirmPassword)
    {
        ErrorMessage = "";
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 8)
        {
            ErrorMessage = "Le mot de passe doit contenir au moins 8 caractères.";
            return false;
        }
        if (newPassword != confirmPassword)
        {
            ErrorMessage = "La confirmation ne correspond pas.";
            return false;
        }

        try
        {
            await _auth.ChangePasswordAsync(_userId, _oldPassword, newPassword);
            RequestClose(true);
            return true;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            return false;
        }
    }

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
