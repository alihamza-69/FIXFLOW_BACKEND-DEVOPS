using System.Text.Json.Serialization;
using FixFlow.Application.DTOs;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace FixFlow.SharedUI.Services;

public sealed class FixFlowRealtimeClient : IAsyncDisposable
{
    private readonly FixFlowSessionState _session;
    private readonly string _hubUrl;
    private HubConnection? _connection;

    public event Action<ServiceRequestDto>? OnRequestCreated;
    public event Action<ServiceRequestDto>? OnRequestUpdated;
    public event Action<ServiceRequestDto>? OnRequestAssigned;
    public event Action<NotificationDto>? OnNotificationReceived;

    public FixFlowRealtimeClient(FixFlowSessionState session, Uri apiBaseUri)
    {
        _session = session;
        _hubUrl = new Uri(apiBaseUri, "hubs/fixflow").ToString();
    }

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        if (!_session.IsAuthenticated) return;
        if (_connection is { State: HubConnectionState.Connected or HubConnectionState.Connecting }) return;

        _connection = new HubConnectionBuilder()
            .WithUrl(_hubUrl, options =>
            {
                options.AccessTokenProvider = () => Task.FromResult(_session.Token);
            })
            .AddJsonProtocol(opts =>
            {
                opts.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            })
            .WithAutomaticReconnect()
            .Build();

        _connection.On<ServiceRequestDto>("RequestCreated", req => OnRequestCreated?.Invoke(req));
        _connection.On<ServiceRequestDto>("RequestUpdated", req => OnRequestUpdated?.Invoke(req));
        _connection.On<ServiceRequestDto>("RequestAssigned", req => OnRequestAssigned?.Invoke(req));
        _connection.On<NotificationDto>("NotificationReceived", n =>
        {
            _session.SetUnreadCount(_session.UnreadNotifications + 1);
            OnNotificationReceived?.Invoke(n);
        });

        _connection.Reconnected += _ =>
        {
            _session.SetSignalRStatus(true);
            return Task.CompletedTask;
        };

        _connection.Closed += _ =>
        {
            _session.SetSignalRStatus(false);
            return Task.CompletedTask;
        };

        try
        {
            await _connection.StartAsync(ct);
            _session.SetSignalRStatus(true);
        }
        catch
        {
            _session.SetSignalRStatus(false);
        }
    }

    public async Task DisconnectAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
        _session.SetSignalRStatus(false);
    }

    public ValueTask DisposeAsync() => new(DisconnectAsync());
}
