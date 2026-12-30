using Deadfall.Core;
using Deadfall.Rules.Combat;
using UnityEngine;

namespace Deadfall.Combat
{
    /// <summary>Shared finishes for the weapon shell only. Optics, hands and accessories keep their own materials.</summary>
    public static class WeaponFinish
    {
        private static readonly Material[,] Palette = new Material[3, 3];

        public static Color Energy(WeaponTier tier) => tier == WeaponTier.Prototype
            ? new Color(.68f, .26f, 1f) : new Color(.14f, 1f, .79f);

        private static Material Surface(WeaponTier tier, int channel)
        {
            ref Material m = ref Palette[(int)tier, channel];
            if (m) return m;
            bool high = tier == WeaponTier.Prototype;
            Color coat = high ? new Color(.085f,.076f,.125f) : new Color(.98f,.68f,.21f);
            Color steel = high ? new Color(.21f,.19f,.28f) : new Color(.24f,.33f,.37f);
            m = channel == 2 ? RuntimeMaterials.CreateEmissive(Energy(tier), 1.65f)
                             : RuntimeMaterials.CreateLit(channel == 1 ? steel : coat);
            m.name = $"Forge {tier} {channel}";
            if (channel != 2)
            {
                m.SetFloat("_Metallic", .52f);
                m.SetFloat("_Smoothness", .48f);
            }
            return m;
        }

        public static Material Resolve(Material original, WeaponTier tier)
        {
            if (!original || tier == WeaponTier.Standard || tier > WeaponTier.Prototype ||
                !original.name.StartsWith("Model C_")) return original;
            // Preserve grips, bore and dark seams. Map the shared weapon palettes by authored swatch.
            int channel = original.name.Substring(8) switch
            {
                "101519" or "080B0D" or "161C22" or "171B1D" or "22292C" => -1,
                "F5A139" or "E09C29" or "F66516" or "B48B4A" or "BCC8CC" => 2,
                "39444B" or "49565E" or "74818A" or "77858A" => 1,
                _ => 0
            };
            return channel < 0 ? original : Surface(tier,channel);
        }

        public static void Apply(GameObject model, WeaponTier tier)
        {
            if (!model || tier == WeaponTier.Standard || tier > WeaponTier.Prototype) return;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "Irons") continue;
                var materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = Resolve(materials[i],tier);
                }
                r.sharedMaterials = materials;
            }
        }
    }
}
