using System.Collections.Generic;
using AutoPermits.Utilities;
using Multiplayer.API;
using RimWorld;
using UnityEngine;
using Verse;

namespace AutoPermits.Dialogs;

public class Dialog_ConfigureAutoPermits : Window
{
    private const float SingleRowOffset = 20f;
    private const float SingleRowWithSpacingOffset = SingleRowOffset + 4f;
    private const float LineOffset = 2f;

    private Vector2 scrollPos = Vector2.zero;
    private readonly Pawn royalPawn;
    // Refilled every frame, only reused to avoid allocating a new list each time
    private readonly List<FactionPermit> resourcePermits = [];

    public Dialog_ConfigureAutoPermits(Pawn pawn)
    {
        royalPawn = pawn;
        doCloseX = true;
        optionalTitle = "AP_AutoPermitTitle".Translate();
    }

    public override Vector2 InitialSize => new(600, 800);

    public override void DoWindowContents(Rect inRect)
    {
        // Do not cache the active permits for MP compatibility, as the currently
        // available permits could change due to other player interactions.
        var permits = royalPawn?.royalty?.AllFactionPermits;
        if (permits == null)
        {
            Close();
            return;
        }

        resourcePermits.Clear();
        foreach (var permit in permits)
        {
            // Permits without a faction can't be used, so there's nothing to configure
            if (permit.Faction != null && permit.IsResourcePermit())
                resourcePermits.Add(permit);
        }

        permits = resourcePermits;
        if (permits.Count == 0)
        {
            Widgets.Label(GetRect(0, inRect), "AP_NoValidPermits".Translate(royalPawn.Named("PAWN")));
            return;
        }

        inRect.SplitHorizontally(SingleRowWithSpacingOffset * 4f + 6f, out var header, out inRect);
        inRect.SplitHorizontally(inRect.height - SingleRowWithSpacingOffset * 1.25f, out inRect, out var footer);

        // Is there any mod that adds permits to factions others than Empire?
        // May as well be safe and add special handling for those just in case.
        permits.Sort(ComparePermits);
        var factionCount = 1;
        for (var i = 1; i < permits.Count; i++)
        {
            if (permits[i].Faction != permits[i - 1].Faction)
                factionCount++;
        }

        var height = permits.Count * SingleRowOffset;
        if (factionCount > 1) height += factionCount * SingleRowOffset + (factionCount - 1) * LineOffset * 2;

        Faction currentFaction = null;
        var pos = 0f;

        DrawHeader(header);

        Widgets.BeginScrollView(inRect, ref scrollPos, new Rect(0, 0, inRect.width, height));

        foreach (var permit in permits)
        {
            // If there's permits from 2 or more factions, there'll be categories
            if (factionCount > 1)
                DrawFaction(inRect, ref pos, permit, ref currentFaction);
            DrawPermit(inRect, ref pos, permit);
        }

        Widgets.EndScrollView();

        DrawFooter(footer);
    }

    private void DrawHeader(Rect inRect)
    {
        Widgets.BeginGroup(inRect);

        Widgets.Label(GetRect(0, inRect), "AP_AutoPermitModeExplanation".Translate());

        if (DrawSettingCheckbox(GetRect(SingleRowWithSpacingOffset, inRect), "AP_UseOnCaravan", royalPawn.royalty.UsePermitsOnCaravans(), out var value))
            SetUseOnCaravan(royalPawn, value);
        if (DrawSettingCheckbox(GetRect(SingleRowWithSpacingOffset * 2, inRect), "AP_ColonyMapsOnly", royalPawn.royalty.UsePermitsOnColonyMapsOnly(), out value))
            SetColonyMapsOnly(royalPawn, value);

        Widgets.DrawLineHorizontal(0, SingleRowWithSpacingOffset * 3.5f, inRect.width);

        Widgets.EndGroup();
    }

    // Returns true if the player changed the value
    private static bool DrawSettingCheckbox(Rect rect, string key, bool current, out bool value)
    {
        value = current;
        Widgets.CheckboxLabeled(rect, key.Translate(), ref value);
        TooltipHandler.TipRegion(rect, (key + "_Tooltip").Translate());
        return value != current;
    }

    private void DrawFooter(Rect inRect)
    {
        Widgets.BeginGroup(inRect);

        var text = "AP_TriggerAllPermits".Translate();
        var size = text.GetWidthCached() + 6f;
        var halfSize = size / 2f;
        // Display the button at the center of the dialog
        if (Widgets.ButtonText(new Rect(inRect.center.x - halfSize, 0, size, inRect.height), text))
            TriggerAllPermits(royalPawn);

        Widgets.EndGroup();
    }

    private void DrawFaction(Rect inRect, ref float pos, FactionPermit permit, ref Faction currentFaction)
    {
        // If a faction is changed, or a new one is picked
        if (currentFaction == permit.Faction)
            return;

        if (pos > 0)
        {
            pos += LineOffset;
            if (ShouldDraw(pos, inRect, LineOffset))
                Widgets.DrawLineHorizontal(0, pos, inRect.width);
            pos += LineOffset;
        }

        currentFaction = permit.Faction;

        if (ShouldDraw(pos, inRect))
            Widgets.Label(GetRect(pos, inRect), currentFaction.NameColored);

        pos += SingleRowOffset;
    }

    private void DrawPermit(Rect inRect, ref float pos, FactionPermit permit)
    {
        if (ShouldDraw(pos, inRect))
        {
            var rect = GetRect(pos, inRect);
            rect.SplitVertically(rect.width - ModeButtonWidth, out var labelRect, out var buttonRect);

            Widgets.Label(labelRect, permit.Permit.LabelCap);

            var current = permit.AutoUse();
            if (Widgets.ButtonText(buttonRect, ModeLabel(current)))
            {
                var options = new List<FloatMenuOption>(AllModes.Length);
                foreach (var mode in AllModes)
                {
                    // Capture the permit data, not the permit itself, in case it's removed before the option is picked
                    var permitDef = permit.Permit;
                    var faction = permit.Faction;
                    options.Add(new FloatMenuOption(ModeLabel(mode), () => SetAutoPermitState(royalPawn, permitDef, faction, mode)));
                }

                Find.WindowStack.Add(new FloatMenu(options));
            }

            TooltipHandler.TipRegion(buttonRect, ModeTooltip(current));
        }

        pos += SingleRowOffset;
    }

    // In the order they're shown in the float menu
    private static readonly AutoUseMode[] AllModes = [AutoUseMode.WheneverPossible, AutoUseMode.OnCooldownEnd, AutoUseMode.Never];

    private static string ModeLabel(AutoUseMode mode) => ("AP_AutoUseMode_" + mode).Translate();

    private static string ModeTooltip(AutoUseMode mode) => ("AP_AutoUseMode_" + mode + "_Tooltip").Translate();

    private static float ModeButtonWidth
    {
        get
        {
            // Wide enough for the longest label (in the current language), with some padding
            var width = 0f;
            foreach (var mode in AllModes)
                width = Mathf.Max(width, ModeLabel(mode).GetWidthCached());
            return width + 20f;
        }
    }

    [SyncMethod]
    private static void SetAutoPermitState(Pawn pawn, RoyalTitlePermitDef permitDef, Faction faction, AutoUseMode autoUsePermit)
    {
        // The usual sanity checks
        if (pawn?.royalty?.AllFactionPermits == null || permitDef == null || faction == null)
            return;

        var permit = pawn.royalty.GetPermit(permitDef, faction);
        // Check if the pawn still has the permit, especially useful for MP as the call may end up delayed
        if (permit != null)
            permit.AutoUse() = autoUsePermit;
    }

    [SyncMethod]
    private static void SetUseOnCaravan(Pawn pawn, bool value)
    {
        // The usual sanity checks
        if (pawn?.royalty != null)
            pawn.royalty.UsePermitsOnCaravans() = value;
    }

    [SyncMethod]
    private static void SetColonyMapsOnly(Pawn pawn, bool value)
    {
        // The usual sanity checks
        if (pawn?.royalty != null)
            pawn.royalty.UsePermitsOnColonyMapsOnly() = value;
    }

    [SyncMethod]
    private static void TriggerAllPermits(Pawn pawn) => PermitUtil.TryTriggerAllPermits(pawn);

    private static Rect GetRect(float pos, Rect inRect) => new(0, pos, inRect.width, SingleRowOffset);

    private bool ShouldDraw(float pos, Rect inRect, float margin = SingleRowOffset) => scrollPos.y - margin <= pos && scrollPos.y + inRect.height >= pos;

    private static int ComparePermits(FactionPermit a, FactionPermit b)
    {
        var result = string.CompareOrdinal(a.Faction.def.defName, b.Faction.def.defName);
        // Keep factions that share a def in separate groups
        if (result == 0)
            result = a.Faction.loadID.CompareTo(b.Faction.loadID);
        return result != 0 ? result : string.CompareOrdinal(a.Permit.defName, b.Permit.defName);
    }
}