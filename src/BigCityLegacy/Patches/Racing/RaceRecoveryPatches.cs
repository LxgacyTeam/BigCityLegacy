using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;

[HarmonyPatch]
internal static class RaceRecoveryPatches
{
    private sealed class Spawn
    {
        internal Vector3 Position;
        internal Quaternion Rotation;
        internal bool Pending;
        internal int CheckpointsPassed;
        internal Vector3 PreviousPosition;
        internal bool HasPosition;
        internal Dictionary<Bonus, float> HealthCooldowns;
    }

    private sealed class Course
    {
        internal RaceDirection[] Checkpoints;
        internal SphereCollider[] HealthBonuses;
    }

    private const float HealthBonusCooldown = 5000f;
    private const float VehicleContactMargin = 1.25f;
    private static readonly ConditionalWeakTable<NetRace, Course> courses = new ConditionalWeakTable<NetRace, Course>();
    private static readonly ConditionalWeakTable<Bonus, Course> raceBonuses = new ConditionalWeakTable<Bonus, Course>();

    internal static void SetCourse(NetRace race, RaceDirectionPoints track, GameObject obstacles)
    {
        var course = new Course
        {
            Checkpoints = track.GetComponentsInChildren<RaceDirection>(true),
            HealthBonuses = obstacles
                ? obstacles.GetComponentsInChildren<Bonus>(true).Where(bonus => bonus.type == Bonus.BonusType.BonusKey)
                    .Select(bonus => bonus.GetComponent<SphereCollider>()).Where(sphere => sphere).ToArray()
                : Array.Empty<SphereCollider>()
        };
        courses.Remove(race);
        courses.Add(race, course);
        foreach (var collider in course.HealthBonuses) raceBonuses.Add(collider.GetComponent<Bonus>(), course);
    }

    [HarmonyPatch(typeof(Bonus), "OnTriggerEnter"), HarmonyPrefix]
    private static bool UseServerHealthBonuses(Bonus __instance)
    {
        return !NetManager.isServer || !raceBonuses.TryGetValue(__instance, out _);
    }

    private const float ExitHoldMilliseconds = 1000f;
    private const UI_EventProgressCenter.Type ExitProgress = UI_EventProgressCenter.Type.Count;
    private static readonly ConditionalWeakTable<NetRace.Racer, Spawn> starts = new ConditionalWeakTable<NetRace.Racer, Spawn>();
    private static InputControl heldInput;
    private static CarControl heldCar;
    private static UI_EventProgressCenter.Item exitItem;
    private static float started;
    private static bool waitForRelease;

    [HarmonyPatch(typeof(NetRace), "SpawnCarsOnServer"), HarmonyPostfix]
    private static void RememberGrid(NetRace __instance)
    {
        if (!NetManager.isServer || !__instance.startPoses) return;
        for (int i = 0; i < __instance.players.Count && i < __instance.startPoses.items.Length; i++)
        {
            if (!(__instance.players[i] is NetRace.Racer racer)) continue;
            var grid = __instance.startPoses.items[i];
            var start = starts.GetOrCreateValue(racer);
            start.Position = grid.pos;
            start.Rotation = Quaternion.Euler(grid.rot);
            start.Pending = false;
            start.CheckpointsPassed = 0;
            start.HasPosition = false;
            start.HealthCooldowns?.Clear();
        }
    }

    [HarmonyPatch(typeof(CarControl), "LiveChanget"), HarmonyPrefix]
    private static void QueueRecovery(CarControl __instance, bool now_dead, bool isInitLive)
    {
        if (!NetManager.isServer || !now_dead || isInitLive || !__instance.net_control) return;
        foreach (var active in Net_BaseEvent.instances)
        {
            if (!(active is NetRace race) || race.state != Net_BaseEvent.CurState.Race) continue;
            foreach (var entry in race.players)
            {
                if (!(entry is NetRace.Racer racer) || !racer.isCanSend || racer.finishTime != 0 ||
                    racer.takeCar != __instance.net_control || !starts.TryGetValue(racer, out var start)) continue;
                var input = racer.input ? racer.input.input : null;
                if (input && input.currentPlayer && input.currentPlayer.parent_control == __instance)
                {
                    if (nTime.NetworkTimeCached >= race.beginRaceTime && courses.TryGetValue(race, out var course))
                        TrackPosition(race, course, start, __instance, false);
                    start.Pending = true;
                }
                return;
            }
        }
    }

    [HarmonyPatch(typeof(CarControl), "KillIt"), HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> PreserveDriver(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.Method(typeof(Control), "SetLive");
        var replacement = AccessTools.Method(typeof(RaceRecoveryPatches), nameof(ApplyExplosionToOccupant));
        var matcher = new CodeMatcher(instructions).MatchForward(false, new CodeMatch(instruction => instruction.Calls(original)))
            .ThrowIfInvalid("CarControl.KillIt no longer calls Control.SetLive on its occupants.");
        matcher.Instruction.opcode = OpCodes.Call;
        matcher.Instruction.operand = replacement;
        return matcher.InstructionEnumeration();
    }

    private static void ApplyExplosionToOccupant(Control occupant, float health, bool isInitLive, WhoKill who)
    {
        if (NetManager.isServer && occupant is PlayerControl && occupant.parent_control is CarControl car && car.net_control)
        {
            foreach (var active in Net_BaseEvent.instances)
            {
                if (!(active is NetRace race) || race.state != Net_BaseEvent.CurState.Race) continue;
                foreach (var entry in race.players)
                    if (entry is NetRace.Racer racer && racer.takeCar == car.net_control &&
                        starts.TryGetValue(racer, out var start) && start.Pending)
                        return;
            }
        }
        occupant.SetLive(health, isInitLive, who);
    }

    private static void TrackPosition(NetRace race, Course course, Spawn start, CarControl car, bool collectHealth)
    {
        var position = car.body_pos;
        var previous = start.HasPosition ? start.PreviousPosition : position;
        start.PreviousPosition = position;
        start.HasPosition = true;
        // A position jump (for example a manual respawn) is a new sample, not a path across the map.
        if ((position - previous).sqrMagnitude > 35f * 35f) previous = position;
        int count = course.Checkpoints.Length;
        if (count > 0 && start.CheckpointsPassed < (long)count * Mathf.Max(1, race.lapsCount))
        {
            var checkpoint = course.Checkpoints[start.CheckpointsPassed % count];
            if (Touches(previous, position, checkpoint.transform.position + Vector3.up,
                LegacyRaceCheckpointTrigger.GetRadius(checkpoint) + VehicleContactMargin))
            {
                start.CheckpointsPassed++;
                var spawn = checkpoint.ourPoint;
                start.Position = spawn ? spawn.transform.position : checkpoint.transform.position;
                start.Rotation = spawn ? spawn.transform.rotation : checkpoint.transform.rotation;
            }
        }

        if (!collectHealth) return;
        float now = nTime.GameThisFrame;
        foreach (var sphere in course.HealthBonuses)
        {
            if (!sphere || !sphere.gameObject.activeInHierarchy) continue;
            var center = sphere.transform.TransformPoint(sphere.center);
            var scale = sphere.transform.lossyScale;
            float radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            if (!Touches(previous, position, center, radius + VehicleContactMargin)) continue;
            if (start.HealthCooldowns == null) start.HealthCooldowns = new Dictionary<Bonus, float>();
            var bonus = sphere.GetComponent<Bonus>();
            if (start.HealthCooldowns.TryGetValue(bonus, out float next) && now < next) continue;
            start.HealthCooldowns[bonus] = now + HealthBonusCooldown;
            car.AddLive(30);
        }
    }

    private static bool Touches(Vector3 previous, Vector3 position, Vector3 center, float radius)
    {
        var movement = position - previous;
        float distance = movement.sqrMagnitude;
        float t = distance > 0f ? Mathf.Clamp01(Vector3.Dot(center - previous, movement) / distance) : 0f;
        return (previous + movement * t - center).sqrMagnitude <= radius * radius;
    }

    [HarmonyPatch(typeof(NetRace.Racer), "isCanDiscvalificate"), HarmonyPostfix]
    private static void KeepRacer(NetRace.Racer __instance, ref bool __result)
    {
        if (NetManager.isServer && __instance.isCanSend &&
            starts.TryGetValue(__instance, out var start) && start.Pending) __result = false;
    }

    [HarmonyPatch(typeof(NetRace), "UpdateServer"), HarmonyPrefix]
    private static void RestoreVehicle(NetRace __instance)
    {
        if (!NetManager.isServer || __instance.state != Net_BaseEvent.CurState.Race) return;
        courses.TryGetValue(__instance, out var course);
        foreach (var entry in __instance.players)
        {
            if (!(entry is NetRace.Racer racer) || !racer.isCanSend || racer.finishTime != 0 ||
                !starts.TryGetValue(racer, out var start)) continue;
            var connection = racer.input;
            if (!connection || !connection.input || !connection.spawn) continue;
            var input = connection.input;
            var player = input.currentPlayer;
            var wreck = racer.takeCar;
            if (!player || !player.isAlive || !wreck || player.parent_control != wreck.control)
            {
                start.HasPosition = start.Pending = false;
                continue;
            }
            if (!start.Pending)
            {
                if (nTime.NetworkTimeCached >= __instance.beginRaceTime && wreck.control is CarControl current &&
                    current.isAlive && course != null)
                    TrackPosition(__instance, course, start, current, true);
                continue;
            }
            start.Pending = false;
            start.HasPosition = false;
            try
            {
                var car = __instance.AddCarToUser(input, start.Position, racer) as CarControl;
                if (!car || !car.net_control) continue;
                float groundRange = start.CheckpointsPassed > 0 || __instance.isParkur ? 0f : 3f;
                car.Align(start.Position, start.Rotation, groundRange, true);
                car.ResetBodyForces();
                racer.takeCar = car.net_control;
                player.SetParentControl(car);
                connection.spawn.Spawn(car.body_pos, car.body_rot, false, false);
                car.net_control.smoothSync.teleport(nTime.NetworkTimeCached, car.body_pos, car.body_rot, true);
                if (wreck && wreck != car.net_control) NetworkServer.Destroy(wreck.gameObject);
            }
            catch (Exception exception)
            {
                BigCityLegacyPlugin.Log.LogWarning("Cannot restore race vehicle: " + exception);
            }
        }
    }

    [HarmonyPatch(typeof(UI_SitSelect), "SetVisible"), HarmonyPrefix]
    private static bool HoldRaceExit(bool b, InputControl input)
    {
        if (!input || input != InputControl.firstUser) return true;
        if (!b && waitForRelease)
        {
            waitForRelease = false;
            CancelExitHold();
            return false;
        }
        var player = input.currentPlayer;
        if (!b || !player || !(player.parent_control is CarControl car) || !CanHoldExit(car)) return true;
        if (waitForRelease) return false;
        heldInput = input;
        heldCar = car;
        waitForRelease = true;
        started = nTime.GameThisFrame;
        var center = UI_EventProgressCenter.me;
        if (center)
        {
            var item = center.items.FirstOrDefault(value => value.type == ExitProgress);
            if (item == null)
            {
                var source = center.items.FirstOrDefault(value => value.type == UI_EventProgressCenter.Type.Respaum);
                item = new UI_EventProgressCenter.Item { type = ExitProgress, texture = source?.texture };
                center.items.Add(item);
            }
            item.name = LegacyLocalizer.Text("Leave race", "Покинуть гонку");
            center.Begin(ExitProgress, ExitHoldMilliseconds);
            exitItem = item;
        }
        return false;
    }

    internal static void TickExitHold()
    {
        if (!heldInput) return;
        var player = heldInput.currentPlayer;
        if (!player || player.parent_control != heldCar || !CanHoldExit(heldCar) || !Application.isFocused)
        {
            if (!Application.isFocused || heldInput != InputControl.firstUser) waitForRelease = false;
            CancelExitHold();
            return;
        }
        if (nTime.GameThisFrame - started < ExitHoldMilliseconds) return;
        CancelExitHold();
        player.ExitFromParent();
    }

    private static bool CanHoldExit(CarControl car)
    {
        var race = Net_BaseEvent.curUserInRaceInst as NetRace;
        return race && race.state == Net_BaseEvent.CurState.Race && car && car.isAlive && !MenuEsc.me &&
            !LegacyQuickMap.Visible && !Loading.me;
    }

    private static void CancelExitHold()
    {
        if (exitItem?.imgGO) exitItem.Cancel();
        exitItem = null;
        heldInput = null;
        heldCar = null;
    }
}
