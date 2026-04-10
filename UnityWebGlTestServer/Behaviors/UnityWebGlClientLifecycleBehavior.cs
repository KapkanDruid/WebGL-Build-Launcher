using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;

namespace UnityWebGlTestServer.Behaviors;

public sealed class UnityWebGlClientLifecycleBehavior : BackgroundService
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _connectedClients = new(StringComparer.OrdinalIgnoreCase);
    private readonly IHostApplicationLifetime _hostApplicationLifetime;
    private readonly TimeSpan _clientTimeout = TimeSpan.FromSeconds(15);
    private readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(3);
    private int _hasSeenAnyClient;

    public UnityWebGlClientLifecycleBehavior(IHostApplicationLifetime hostApplicationLifetime)
    {
        _hostApplicationLifetime = hostApplicationLifetime;
    }

    public void OpenClient(string clientId)
    {
        _connectedClients[clientId] = DateTimeOffset.UtcNow;
        Interlocked.Exchange(ref _hasSeenAnyClient, 1);
    }

    public void HeartbeatClient(string clientId)
    {
        _connectedClients[clientId] = DateTimeOffset.UtcNow;
        Interlocked.Exchange(ref _hasSeenAnyClient, 1);
    }

    public void CloseClient(string clientId)
    {
        _connectedClients.TryRemove(clientId, out _);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            RemoveExpiredClients();

            if (Interlocked.CompareExchange(ref _hasSeenAnyClient, 0, 0) == 1 && _connectedClients.IsEmpty)
            {
                _hostApplicationLifetime.StopApplication();
                return;
            }

            await Task.Delay(_pollInterval, stoppingToken);
        }
    }

    private void RemoveExpiredClients()
    {
        DateTimeOffset expirationThreshold = DateTimeOffset.UtcNow - _clientTimeout;
        foreach (KeyValuePair<string, DateTimeOffset> clientEntry in _connectedClients)
        {
            if (clientEntry.Value < expirationThreshold)
            {
                _connectedClients.TryRemove(clientEntry.Key, out _);
            }
        }
    }
}
