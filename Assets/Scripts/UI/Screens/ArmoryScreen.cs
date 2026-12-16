using UnityEngine;
using Emberfall.Core.Data;
using Emberfall.Core.Session;

namespace Emberfall.UI.Screens
{
    /// <summary>
    /// The Armory (DESIGN-SINKS.md): behind the Proving, sells armor presets, Brands, Echoes and a
    /// hero copy for Valor. Everything it does is SinkShopScreen's; this says which shop it is.
    /// </summary>
    public sealed class ArmoryScreen : SinkShopScreen
    {
        public override ScreenId Id { get { return ScreenId.Armory; } }

        protected override SinkShopId Shop { get { return SinkShopId.Armory; } }
        protected override string Title { get { return "THE ARENA SHOP"; } }
        protected override string PurseLabel { get { return "ARENA COINS"; } }
        protected override Sprite PurseIcon { get { return TextureLab.Sigil(0, 64); } }
        protected override Color PurseTint { get { return UITheme.Gold; } }
        // N1: the painted valor coin on the counter and the price pills (IconsPick.ArenaCoinKey); the sigil above is the fallback.
        protected override string PurseKey { get { return IconsPick.ArenaCoinKey(); } }
        protected override string EarnedFrom { get { return "EARNED IN THE ARENA"; } }
    }
}
