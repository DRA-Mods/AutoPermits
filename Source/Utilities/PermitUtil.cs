using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Waylith.Injection;

namespace AutoPermits.Utilities;

[StaticConstructorOnStartup]
public static class PermitUtil
{
    private static readonly Type StoneDropType;
    private static readonly AccessTools.FieldRef<RoyalTitlePermitWorker_Targeted, Faction> StoneDropFactionField;
    // private static readonly ThingDef RoyalPermitDropSpot = DefDatabase<ThingDef>.GetNamedSilentFail("");

    static PermitUtil()
    {
        var type = AccessTools.TypeByName("VFEEmpire.RoyalTitlePermitWorker_Stone");
        if (type == null)
            return;

        if (!typeof(RoyalTitlePermitWorker_Targeted).IsAssignableFrom(type))
        {
            Log.Warning($"[{AutoPermitsModCore.ModName}] - VFEEmpire.RoyalTitlePermitWorker_Stone is not a subtype of {nameof(RoyalTitlePermitWorker_Targeted)}");
            return;
        }

        var field = AccessTools.Field(type, "faction");
        if (field == null || field.IsStatic || !typeof(Faction).IsAssignableFrom(field.FieldType))
        {
            Log.Warning($"[{AutoPermitsModCore.ModName}] - VFEEmpire.RoyalTitlePermitWorker_Stone is not a faction field, or it's static/of incorrect type.");
            return;
        }

        try
        {
            StoneDropFactionField = AccessTools.FieldRefAccess<RoyalTitlePermitWorker_Targeted, Faction>(field);
            StoneDropType = type;
        }
        catch (Exception e)
        {
            Log.Warning($"[{AutoPermitsModCore.ModName}] - VFEEmpire.RoyalTitlePermitWorker_Stone caused an exception when accessing faction field:\n{e}");
        }
    }

    [InjectedField(Default = AutoUseMode.Never)]
    public static extern ref AutoUseMode AutoUse(this FactionPermit permit);

    private static bool IsStoneDropWorker(RoyalTitlePermitWorker worker) => StoneDropType?.IsInstanceOfType(worker) == true;

    public static bool IsResourcePermit(this FactionPermit permit)
        => permit.Permit.Worker is RoyalTitlePermitWorker_DropResources || IsStoneDropWorker(permit.Permit.Worker);

    public static bool HasAnyResourcePermit(this Pawn_RoyaltyTracker royalty)
        => royalty?.AllFactionPermits.Any(IsResourcePermit) == true;

    // Only vanilla's resource drops can be sent to caravans, and only if the permit is usable on the world map
    public static bool IsCaravanResourcePermit(this FactionPermit permit)
        => permit.Permit.usableOnWorldMap && permit.Permit.Worker is RoyalTitlePermitWorker_DropResources;

    public static bool HasAnyCaravanResourcePermit(this Pawn_RoyaltyTracker royalty)
        => royalty?.AllFactionPermits.Any(IsCaravanResourcePermit) == true;

    public static void TryTriggerAllPermits(LookTargets singleTarget)
    {
        if (singleTarget.targets.Count == 1 && singleTarget.targets[0].Thing is Pawn pawn)
            TryTriggerAllPermits(pawn);
    }

    public static void TryTriggerAllPermits(Pawn pawn)
    {
        // The usual sanity checks
        if (pawn?.royalty?.AllFactionPermits == null)
            return;

        foreach (var permit in pawn.royalty.AllFactionPermits)
            permit.TryTriggerPermit(pawn);
    }

    public static bool TryTriggerPermit(this FactionPermit permit, LookTargets singleTarget)
        => singleTarget.targets.Count == 1 && singleTarget.targets[0].Thing is Pawn pawn && permit.TryTriggerPermit(pawn);

    public static bool TryTriggerPermit(this FactionPermit permit, Pawn pawn)
    {
        if (permit.OnCooldown || permit.AutoUse() == AutoUseMode.Never ||pawn.royalty == null || pawn.Downed || pawn.IsSlave || pawn.IsQuestLodger())
            return false;
        // Vanilla only shows the call aid gizmo for IsColonistPlayerControlled pawns. Same check, minus Spawned (to allow caravans),
        // and minus its slave exception, since slaves can't call aid anyway.
        if (!pawn.IsColonist || pawn.MentalStateDef != null || pawn.HostFaction != null)
            return false;
        // Like vanilla, don't allow calling aid from a hostile faction
        if (permit.Faction == null || permit.Faction.HostileTo(Faction.OfPlayer))
            return false;

        var caravan = pawn.GetCaravan();
        if (caravan != null)
        {
            if (!pawn.royalty.UsePermitsOnCaravans() || !permit.IsCaravanResourcePermit())
                return false;
            var caravanPermit = (RoyalTitlePermitWorker_DropResources)permit.Permit.Worker;

            var mass = caravan.MassUsage + permit.Permit.royalAid.itemsToDrop.Sum(itemToDrop => itemToDrop.thingDef.BaseMass * itemToDrop.count);
            if (mass > caravan.MassCapacity)
                return false;

            caravanPermit.CallResourcesToCaravan(pawn, permit.Faction, true);
            return true;
        }

        if (!pawn.Spawned)
            return false;
        var map = pawn.Map;
        if (pawn.royalty.UsePermitsOnColonyMapsOnly() && map.ParentFaction != Faction.OfPlayerSilentFail)
            return false;
        // Same map restrictions as vanilla's call aid gizmo and RoyalTitlePermitWorker.AidDisabled_NewTemp
        if (map.generatorDef.isUnderground || (map.IsPocketMap && map.generatorDef.disableCallAid))
            return false;
        if (permit.Permit.layerBlacklist?.Contains(map.Tile.LayerDef) == true)
            return false;

        if (permit.Permit.Worker is not RoyalTitlePermitWorker_Targeted targetedPermit)
            return false;

        if (targetedPermit is RoyalTitlePermitWorker_DropResources resourcePermit)
            resourcePermit.faction = permit.Faction;
        else if (IsStoneDropWorker(targetedPermit))
            StoneDropFactionField(targetedPermit) = permit.Faction;
        else
            return false;

        targetedPermit.caller = pawn;
        targetedPermit.map = map;
        targetedPermit.free = true;

        targetedPermit.OrderForceTarget(/*GetDropSpot(map) ?? */DropCellFinder.TradeDropSpot(map));
        return true;
    }

    // public static IntVec3? GetDropSpot(Map map)
    // {
    //     if (RoyalPermitDropSpot == null)
    //         return null;
    //     return map.listerThings.ThingsOfDef(RoyalPermitDropSpot).FirstOrDefault()?.Position;
    // }
}