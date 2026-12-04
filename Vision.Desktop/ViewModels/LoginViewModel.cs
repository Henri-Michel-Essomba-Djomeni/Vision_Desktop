using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Desktop.Services;

namespace Vision.Desktop.ViewModels;

public partial class LoginViewModel : ViewModelBase
{
    private readonly IAuthService _auth;
    private readonly ISessionService _session;
    private readonly IDialogService _dialogs;

    public LoginViewModel(IAuthService auth, ISessionService session, IDialogService dialogs)
    {
        _auth = auth;
        _session = session;
        _dialogs = dialogs;
    }

    [ObservableProperty] private string _username = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = "";

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    // Le PasswordBox n'est pas liable : son contenu arrive via CommandParameter
    [RelayCommand]
    private async Task LoginAsync(object? parameter)
    {
        var box = parameter as PasswordBox;
        string password = box?.Password ?? "";
        if (string.IsNullOrWhiteSpace(Username) || password.Length == 0)
        {
            ErrorMessage = "Saisissez votre identifiant et votre mot de passe.";
            return;
        }

        IsBusy = true;
        ErrorMessage = "";
        try
        {
            var user = await _auth.LoginAsync(Username, password);
            if (user == null)
            {
                ErrorMessage = "Identifiant ou mot de passe incorrect.";
                return;
            }

            // Changement obligatoire avant d'acceder a l'application
            if (user.MustChangePassword)
            {
                var changed = await _dialogs.ShowDialogAsync<ChangePasswordDialogViewModel>((user.Id, password));
                if (!changed)
                {
                    ErrorMessage = "Le changement de mot de passe est obligatoire pour continuer.";
                    return;
                }
                user.MustChangePassword = false;
            }

            box?.Clear();
            Username = "";
            _session.SetUser(user);
        }
        catch (Exception ex)
        {
            ErrorMessage = "Connexion impossible : " + ex.Message;
        }
        finally { IsBusy = false; }
    }
}
