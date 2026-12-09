using AutoPermits.Utilities;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AutoPermits.HarmonyPatches;

// Handles all automatic permit use, for pawns both on maps and in caravans.
// Vanilla's "permit cooldown finished" message (sent from this same method) isn't a reliable trigger:
// it's only sent when TicksGame == LastUsedTick + CooldownTicks exactly, and since variable tick rate
// (tick intervals with delta > 1) was added, that exact tick is often skipped, so the message never shows.
[HarmonyPatch(typeof(Pawn_RoyaltyTracker), nameof(Pawn_RoyaltyTracker.RoyaltyTrackerTickInterval))]
public static class AutoPermitUse
{
    // How often permits set to "whenever possible" retry after their cooldown ended, if they couldn't be used yet
    private const int RetryInterval = 250;

    public static void Postfix(Pawn_RoyaltyTracker __instance, int delta)
    {
        var ticksGame = Find.TickManager.TicksGame;
        // Only computed if needed, since most pawns won't have any permits set to "whenever possible"
        bool? retryTick = null;

        foreach (var permit in __instance.AllFactionPermits)
        {
            switch (permit.AutoUse())
            {
                case AutoUseMode.OnCooldownEnd:
                    if (CooldownEndedWithin(permit, ticksGame, delta))
                        permit.TryTriggerPermit(__instance.pawn);
                    break;
                case AutoUseMode.WheneverPossible:
                    if (permit.OnCooldown)
                        break;
                    // Try right when the cooldown ends, then keep retrying periodically until the permit is used.
                    retryTick ??= __instance.pawn.IsHashIntervalTick(RetryInterval, delta);
                    if (retryTick.Value || CooldownEndedWithin(permit, ticksGame, delta))
                        permit.TryTriggerPermit(__instance.pawn);
                    break;
            }
        }
    }

    // Each call covers the ticks (now - delta, now], so check if the cooldown ended within that range.
    // This results in exactly 1 attempt per cooldown, and never while the permit is still on cooldown.
    private static bool CooldownEndedWithin(FactionPermit permit, int ticksGame, int delta)
    {
        if (permit.LastUsedTick <= 0)
            return false;

        var ticksSinceCooldownEnd = ticksGame - permit.LastUsedTick - permit.Permit.CooldownTicks;
        return ticksSinceCooldownEnd >= 0 && ticksSinceCooldownEnd < delta;
    }
}