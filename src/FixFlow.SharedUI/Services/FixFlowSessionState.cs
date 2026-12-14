using FixFlow.Application.DTOs;
using FixFlow.Domain.Enums;

namespace FixFlow.SharedUI.Services;

public sealed class FixFlowSessionState
{
    public string? Token { get; private set; }
    public UserDto? CurrentUser { get; private set; }
    public bool IsOffline { get; private set; }
    public bool IsSignalRConnected { get; private set; }
    public DateTime? LastSyncUtc { get; private set; }
    public int UnreadNotifications { get; private set; }

    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(Token) && CurrentUser is not null;
    public bool IsAdmin => CurrentUser?.Role == UserRole.Administrator;
    public bool IsTechnician => CurrentUser?.Role == UserRole.Technician;
    public bool IsRequester => CurrentUser?.Role == UserRole.Requester;

    public event Action? OnChange;

    public void SetSession(AuthResponseDto auth)
    {
        Token = auth.Token;
        CurrentUser = auth.User;
        NotifyStateChanged();
    }

    public void ClearSession()
    {
        Token = null;
        CurrentUser = null;
        IsSignalRConnected = false;
        UnreadNotifications = 0;
        NotifyStateChanged();
    }

    public void SetOffline(bool offline, DateTime? lastSyncUtc = null)
    {
        IsOffline = offline;
        if (lastSyncUtc.HasValue) LastSyncUtc = lastSyncUtc;
        NotifyStateChanged();
    }

    public void SetSignalRStatus(bool connected)
    {
        IsSignalRConnected = connected;
        NotifyStateChanged();
    }

    public void SetUnreadCount(int count)
    {
        UnreadNotifications = count;
        NotifyStateChanged();
    }

    private void NotifyStateChanged() => OnChange?.Invoke();
}
