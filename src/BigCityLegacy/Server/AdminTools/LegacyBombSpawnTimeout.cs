using System.Diagnostics;
using UnityEngine;

internal sealed class LegacyBombSpawnTimeout : MonoBehaviour
{
    internal const int Milliseconds = 500;
    private readonly BombSpawnCooldown timer = new BombSpawnCooldown();

    internal static bool TryAccept(NetInputControl input)
    {
        if (!NetManager.isServer) return true;
        if (!input) return false;
        var cooldown = input.GetComponent<LegacyBombSpawnTimeout>() ?? input.gameObject.AddComponent<LegacyBombSpawnTimeout>();
        return cooldown.timer.TryAccept(Stopwatch.GetTimestamp());
    }
}

internal sealed class BombSpawnCooldown
{
    private long? lastAccepted;
    internal bool TryAccept(long now)
    {
        if (lastAccepted.HasValue && (now - lastAccepted.Value) * 1000.0 / Stopwatch.Frequency < LegacyBombSpawnTimeout.Milliseconds)
            return false;
        // Rejected spam does not prolong the interval; never accumulate a burst budget.
        lastAccepted = now;
        return true;
    }
}
