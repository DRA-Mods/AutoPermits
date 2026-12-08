using System.Collections.Generic;
using System.Reflection;
using AutoPermits.Dialogs;
using AutoPermits.Utilities;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AutoPermits.HarmonyPatches;

[HarmonyPatch]
public static class InsertManageAutoPermitOption
{
    // The "Call aid..." gizmo's action: collects every permit's options, then opens a FloatMenu with them.
    private static MethodInfo TargetMethod()
        => MethodUtil.GetLambda(typeof(Pawn_RoyaltyTracker), nameof(Pawn_RoyaltyTracker.RoyalAidGizmo), lambdaOrdinal: 0);

    // Adds the option just before the FloatMenu is created from the list.
    [HarmonyPrefix]
    [HarmonyInfix(typeof(FloatMenu), InnerTargetKind.Constructor, typeof(List<FloatMenuOption>))]
    private static void InsertOption(List<FloatMenuOption> options, [HarmonyOuter] Pawn_RoyaltyTracker __instance)
    {
        if (!__instance.HasAnyResourcePermit())
            return;

        options.Add(new FloatMenuOption(
            "AP_ConfigurePermits".Translate(),
            () => Find.WindowStack.Add(new Dialog_ConfigureAutoPermits(__instance.pawn)),
            MenuOptionPriority.VeryLow));
    }
}