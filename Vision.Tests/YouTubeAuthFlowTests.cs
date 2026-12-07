using System.Net;
using FluentAssertions;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Services;
using Xunit;

namespace Vision.Tests;

// Flux de connexion loopback avec vrai HttpListener local et requete simulee Google
public sealed class YouTubeAuthFlowTests
{
    private static YouTubeAuthService CreateService() => new(
        new FakeSecrets(), new FakeCurrentUser(), new FakeAppSettings(), new HttpClient());

    [Fact]
    public async Task Callback_WithMatchingState_ReturnsCode()
    {
        var service = CreateService();
        var port = YouTubeAuthService.FindFreePort();
        var waitTask = service.WaitForCallbackAsync(port, "etat-1", TimeSpan.FromSeconds(15));

        using var client = new HttpClient();
        await Task.Delay(150);
        var response = await client.GetAsync($"http://127.0.0.1:{port}/?code=code-42&state=etat-1");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = await waitTask;
        result.Code.Should().Be("code-42");
        result.State.Should().Be("etat-1");
    }

    [Fact]
    public async Task Callback_WithWrongState_IsRejected()
    {
        var service = CreateService();
        var port = YouTubeAuthService.FindFreePort();
        var waitTask = service.WaitForCallbackAsync(port, "etat-attendu", TimeSpan.FromSeconds(15));

        using var client = new HttpClient();
        await Task.Delay(150);
        await client.GetAsync($"http://127.0.0.1:{port}/?code=x&state=autre");

        var act = async () => await waitTask;
        var ex = await act.Should().ThrowAsync<YouTubeApiException>();
        ex.Which.Message.Should().Contain("état");
    }

    [Fact]
    public async Task Callback_WithoutResponse_TimesOut()
    {
        var service = CreateService();
        var port = YouTubeAuthService.FindFreePort();

        var act = async () => await service.WaitForCallbackAsync(port, "etat", TimeSpan.FromMilliseconds(600));
        var ex = await act.Should().ThrowAsync<YouTubeApiException>();
        ex.Which.Message.Should().Contain("Délai dépassé");
    }

    private sealed class FakeSecrets : ISecretStore
    {
        public Task<string?> GetAsync(string key, CancellationToken ct = default) => Task.FromResult<string?>(null);
        public Task SetAsync(string key, string value, CancellationToken ct = default) => Task.CompletedTask;
        public Task RemoveAsync(string key, CancellationToken ct = default) => Task.CompletedTask;
        public Task<bool> ContainsAsync(string key, CancellationToken ct = default) => Task.FromResult(false);
    }

    private sealed class FakeAppSettings : IAppSettingService
    {
        public Task<string?> GetAsync(Guid userId, string key, CancellationToken ct = default) =>
            Task.FromResult<string?>(null);
        public Task SetAsync(Guid userId, string key, string value, CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeCurrentUser : ICurrentUserContext
    {
        private readonly PermissionService _permissions = new();
        private readonly User _user = new()
        {
            Id = Guid.NewGuid(), Username = "admin", DisplayName = "Admin",
            Role = UserRole.Admin, IsActive = true
        };
        public User? CurrentUser => _user;
        public bool IsAuthenticated => true;
        public Guid UserId => _user.Id;
        public UserRole Role => _user.Role;
        public Guid? PlayerId => null;
        public bool Can(Permission permission) => _permissions.Can(_user.Role, permission);
        public IReadOnlySet<Position> AllowedPositions() => _permissions.AllowedPositions(_user.Role);
        public event EventHandler? Changed { add { } remove { } }
        public void SetUser(User? user) { }
    }
}
