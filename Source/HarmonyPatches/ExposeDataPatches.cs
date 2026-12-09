using AutoPermits.Utilities;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AutoPermits.HarmonyPatches;

[HarmonyPatch(typeof(Pawn_RoyaltyTracker), nameof(Pawn_RoyaltyTracker.ExposeData))]
public static class ExposeRoyaltyTrackerData
{
    private static void Postfix(Pawn_RoyaltyTracker __instance)
    {
        Scribe_Values.Look(ref __instance.UsePermitsOnCaravans(), "autoPermitsUseOnCaravans", false);
        Scribe_Values.Look(ref __instance.UsePermitsOnColonyMapsOnly(), "autoPermitsUseOnColonyMapsOnly", true);
    }
}

[HarmonyPatch(typeof(FactionPermit), nameof(FactionPermit.ExposeData))]
public static class ExposePermitData
{
    private static void Postfix(FactionPermit __instance)
    {
        Scribe_Values.Look(ref __instance.AutoUse(), "autoPermitsAutoUseMode", AutoUseMode.Never);

        // Older versions saved a bool instead, which matches the cooldown end mode
        if (Scribe.mode == LoadSaveMode.LoadingVars && __instance.AutoUse() == AutoUseMode.Never)
        {
            var legacyAutoUse = false;
            Scribe_Values.Look(ref legacyAutoUse, "autoPermitsAutoUse", false);
            if (legacyAutoUse)
                __instance.AutoUse() = AutoUseMode.OnCooldownEnd;
        }
    }
}