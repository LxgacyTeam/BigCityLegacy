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
        if (!cooldown.timer.TryAccept(Stopwatch.GetTimestamp())) return false;
        int total = 0, owned = 0;
        foreach (var bomb in Object.FindObjectsOfType<NetBomb>())
        {
            if (!bomb.isServer || !bomb.gameObject.activeInHierarchy) continue;
            total++;
            if (bomb.netInputControlInstallIt == input.gameObject) owned++;
        }
        return WithinLimits(total,owned);
    }
    internal static bool WithinLimits(int total,int owned)
    {
        return (LegacyServerLimits.MaxBombs == 0 || total < LegacyServerLimits.MaxBombs) &&
            (LegacyServerLimits.MaxBombsByPlayer == 0 || owned < LegacyServerLimits.MaxBombsByPlayer);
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
