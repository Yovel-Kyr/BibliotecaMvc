using Microsoft.Extensions.Caching.Memory;

namespace BibliotecaMvc.Infrastructure.Security;


public interface ITokenRevocationService
{
    Task RevokeAsync(string id, DateTimeOffset expiresAtUtc, CancellationToken ct = default);
    Task<bool> IsRevokedAsync(string id, CancellationToken ct = default);
}

public sealed class MemoryTokenRevocationService : ITokenRevocationService
{
    private const string Prefijo = "revocado:";

    private readonly IMemoryCache _cache;
    private readonly TimeProvider _time;

    public MemoryTokenRevocationService(IMemoryCache cache, TimeProvider time) => (_cache, _time) = (cache, time);

    public Task RevokeAsync(string id, DateTimeOffset expiresAtUtc, CancellationToken ct = default)
    {
        if (expiresAtUtc > _time.GetUtcNow())
            _cache.Set(Prefijo + id, true, new MemoryCacheEntryOptions
            {
                AbsoluteExpiration = expiresAtUtc,
                Priority = CacheItemPriority.NeverRemove
            });

        return Task.CompletedTask;
    }

    public Task<bool> IsRevokedAsync(string id, CancellationToken ct = default) =>
        Task.FromResult(_cache.TryGetValue(Prefijo + id, out _));
}