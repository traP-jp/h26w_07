namespace Hackathon26Win07.Game.Core.Cooking
{
    internal static partial class HazardResolution
    {
        public static bool IgnitesOil(FallingKind kind, bool hitFire) => kind == FallingKind.Oil && hitFire;
    }
}
