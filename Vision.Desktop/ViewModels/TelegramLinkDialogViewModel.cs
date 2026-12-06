using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;

namespace Vision.Desktop.ViewModels;

// Cible de la liaison : soi-meme (Mon espace) ou un compte choisi (Utilisateurs)
public sealed record TelegramLinkTarget(Guid UserId, string DisplayName);

// Dialogue de liaison : affiche le code puis interroge getUpdates toutes les 3 secondes
public partial class TelegramLinkDialogViewModel : ViewModelBase, IDisposable
{
    private readonly ITelegramLinkService _link;
    private CancellationTokenSource? _pollCts;
    private Guid _userId;
    private string _code = "";

    [ObservableProperty] private string _targetName = "";
    [ObservableProperty] private bool _isConfigured;
    [ObservableProperty] private string _codeText = "";
    [ObservableProperty] private string _instructionText = "";
    [ObservableProperty] private string _expiresText = "";
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = "";
    [ObservableProperty] private bool _isWaiting;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public bool CanCopy => !string.IsNullOrWhiteSpace(CodeText);

    public TelegramLinkDialogViewModel(ITelegramLinkService link)
    {
        _link = link;
        Title = "Lier Telegram";
    }

    public override async Task InitializeAsync(object? parameter)
    {
        if (parameter is TelegramLinkTarget target)
        {
            _userId = target.UserId;
            TargetName = target.DisplayName;
        }

        IsConfigured = await _link.IsConfiguredAsync();
        if (!IsConfigured)
        {
            InstructionText = "Aucun jeton Telegram n'est configuré.";
            ErrorMessage = "Un administrateur doit renseigner le jeton du bot dans Paramètres > Intégrations.";
            return;
        }

        try
        {
            var created = await _link.CreateCodeAsync(_userId);
            _code = created.Code;
            CodeText = created.Code;
            var bot = string.IsNullOrWhiteSpace(created.BotUsername)
                ? "le bot de l'équipe"
                : "@" + created.BotUsername.TrimStart('@');
            InstructionText = $"Envoie /start {created.Code} à {bot}";
            ExpiresText = $"Code valable jusqu'à {created.ExpiresAt:HH:mm} (10 minutes).";
            StatusText = "En attente du message dans Telegram...";
            IsWaiting = true;
            OnPropertyChanged(nameof(CanCopy));

            _pollCts = new CancellationTokenSource();
            _ = PollLoopAsync(created.Code, _pollCts.Token);
        }
        catch (Exception ex)
        {
            ErrorMessage = TelegramRedaction.Redact(ex.Message);
        }
    }

    private async Task PollLoopAsync(string code, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var status = await _link.PollAsync(_userId, code, cancellationToken);
                if (status.State == TelegramLinkState.Linked)
                {
                    StatusText = "Compte lié !";
                    RequestClose(true);
                    return;
                }

                if (status.State is TelegramLinkState.Expired or TelegramLinkState.InvalidCode
                    or TelegramLinkState.NotConfigured)
                {
                    ErrorMessage = status.Message;
                    IsWaiting = false;
                    return;
                }

                StatusText = status.Message;
                await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Fermeture du dialogue
        }
        catch (Exception ex)
        {
            ErrorMessage = TelegramRedaction.Redact(ex.Message);
        }
        finally
        {
            IsWaiting = false;
        }
    }

    [RelayCommand]
    private void CopyCode()
    {
        if (!CanCopy) return;
        try
        {
            System.Windows.Clipboard.SetText(CodeText);
            StatusText = "Code copié dans le presse-papiers.";
        }
        catch (Exception ex)
        {
            ErrorMessage = "Copie impossible : " + TelegramRedaction.Redact(ex.Message);
        }
    }

    [RelayCommand]
    private void Close()
    {
        Dispose();
        RequestClose(false);
    }

    public void Dispose()
    {
        _pollCts?.Cancel();
        _pollCts?.Dispose();
        _pollCts = null;
    }
}
