using UnityEngine;

internal static class LegacyGroundRecovery
{
    private const float Tolerance = .35f;
    private const float SearchHeight = 2048f;
    private static readonly RaycastHit[] surfaces = new RaycastHit[32];
    private static float nextCheck;

    internal static void Tick()
    {
        if (Time.unscaledTime < nextCheck || !LegacyHelpers.IsGameplayRunning) return;
        nextCheck = Time.unscaledTime + .1f;
        var input = InputControl.GetFirstUser();
        var player = input ? input.currentPlayer : null;
        if (!player || !player.isAlive || !player.body || player.parent_control) return;

        var network = player.net_control;
        if (network && (!network.hasAuthority || !network.smoothSync)) return;
        if (input.netInput && input.netInput.spawn && input.netInput.spawn.nowRespawn) return;
        if (!TryFindSurface(player.body_pos, LayerMask.GetMask("Ground"), out Vector3 position)) return;

        Quaternion rotation = player.body_rot;
        if (network)
        {
            network.smoothSync.teleport(nTime.NetworkTimeCached, position, rotation, true);
            network.smoothSync.forceStateSendNextFrame();
        }
        else
        {
            player.SetPosAndRot(position, rotation);
        }
    }

    internal static bool TryFindSurface(Vector3 position, int groundMask, out Vector3 destination)
    {
        destination = position;
        if (groundMask == 0) return false;
        var origin = new Vector3(position.x, position.y + SearchHeight, position.z);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, surfaces, SearchHeight + 1.25f,
            groundMask, QueryTriggerInteraction.Ignore);
        float surfaceY = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = surfaces[i];
            if (hit.normal.y <= .2f) continue;
            // A walkable surface already near the feet can be below an upper road or floor.
            if (hit.point.y <= position.y + Tolerance) return false;
            surfaceY = Mathf.Min(surfaceY, hit.point.y);
        }
        if (float.IsPositiveInfinity(surfaceY)) return false;
        destination.y = surfaceY + .15f;
        return true;
    }
}
