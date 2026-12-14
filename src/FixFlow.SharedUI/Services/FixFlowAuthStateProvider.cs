using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace FixFlow.SharedUI.Services;

public sealed class FixFlowAuthStateProvider : AuthenticationStateProvider, IDisposable
{
    private readonly FixFlowSessionState _session;

    public FixFlowAuthStateProvider(FixFlowSessionState session)
    {
        _session = session;
        _session.OnChange += HandleSessionChanged;
    }

    public override Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (!_session.IsAuthenticated || _session.CurrentUser is null)
        {
            return Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity())));
        }

        var user = _session.CurrentUser;
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role.ToString())
        };

        var identity = new ClaimsIdentity(claims, "FixFlowJwt");
        return Task.FromResult(new AuthenticationState(new ClaimsPrincipal(identity)));
    }

    private void HandleSessionChanged()
    {
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }

    public void Dispose()
    {
        _session.OnChange -= HandleSessionChanged;
    }
}
