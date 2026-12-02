using RimWorld;
using Waylith.Injection;

namespace AutoPermits.Utilities;

public static class RoyaltyUtil
{
    [InjectedField(Default = false)]
    public static extern ref bool UsePermitsOnCaravans(this Pawn_RoyaltyTracker royalty);

    [InjectedField(Default = true)]
    public static extern ref bool UsePermitsOnColonyMapsOnly(this Pawn_RoyaltyTracker royalty);
}