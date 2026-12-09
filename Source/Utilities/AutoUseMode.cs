namespace AutoPermits.Utilities;

public enum AutoUseMode : byte
{
    // Default value, keep it as 0
    Never = 0,
    // Matches the old "auto use" bool, which only triggered the moment the cooldown ended
    OnCooldownEnd = 1,
    WheneverPossible = 2,
}
