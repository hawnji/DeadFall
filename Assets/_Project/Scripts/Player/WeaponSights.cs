using Deadfall.Combat;
using Deadfall.Rules.Combat;
using UnityEngine;

namespace Deadfall.Player
{
    /// <summary>
    /// Where each weapon model's sights are (model space, from Tools/Blender/build_models.py), so aiming down sights
    /// puts the sight line exactly on the screen centre: the aim point the shots go to, and the HUD's aiming dot.
    /// Fitted optics use their own sight line measured from the rail, replacing removable irons.
    /// </summary>
    public static class WeaponSights
    {
        public struct Sight
        {
            /// <summary>Height of the iron or built-in sight line.</summary>
            public float LineY;
            /// <summary>Top of the receiver, where an optic mounts, and how far along the barrel it sits.</summary>
            public float RailY, RailZ;
            /// <summary>The model already has an optic (scope, holo, carry handle): no optic attachments.</summary>
            public bool BuiltInOptic;
            /// <summary>The built-in optic is a magnified scope (scope view when aimed).</summary>
            public bool BuiltInScope;
        }

        public static Sight For(WeaponDefinition def)
        {
            string id = def != null ? def.ContentId : null;
            switch (id)
            {
                // Halberd aperture centre and post tip in halberd_irons().
                case "weapon.halberd_ar": return new Sight { LineY = 0.107f, RailY = 0.066f, RailZ = 0.15f };
                case "weapon.breacher_12": return new Sight { LineY = 0.061f, RailY = 0.053f, RailZ = 0.122f };
                case "weapon.ranger_9": return new Sight { LineY = 0.052f, RailY = 0.044f, RailZ = 0.05f };
                case "weapon.wasp_smg": return new Sight { LineY = 0.094f, RailY = 0.061f, RailZ = 0.145f };
                case "weapon.anvil_lmg": return new Sight { LineY = .116f, RailY = .087f, RailZ = .172f };
                case "weapon.mule_launcher": return new Sight { LineY = .143f, RailY = .115f, RailZ = .156f };
                case "weapon.vesper_dmr": return new Sight { LineY = .092f, RailY = .064f, RailZ = .145f };
                case "weapon.bulldog_44": return new Sight { LineY = .057f, RailY = .044f, RailZ = .092f };
                case "weapon.hailstorm": return new Sight { LineY = .099f, RailY = .07f, RailZ = .159f };
                case "weapon.kestrel_pdw": return new Sight { LineY = .1165f, RailY = .096f, RailZ = .115f };
                default: return new Sight { LineY = 0.06f, RailY = 0.05f, RailZ = 0.12f };
            }
        }

        public static bool CanFitOptic(WeaponDefinition def) => def != null && def.Kind == WeaponKind.Firearm && !For(def).BuiltInOptic;

        /// <summary>The fitted optic, if any (ignored on weapons with a built-in one).</summary>
        public static AttachmentDef Optic(WeaponDefinition def, WeaponMods mods)
        {
            if (mods == null || !CanFitOptic(def)) return null;
            foreach (AttachmentDef a in mods.Attachments) if (a.Slot == AttachmentSlot.Optic) return a;
            return null;
        }

        /// <summary>Height above the rail of each optic's sight line.</summary>
        public static float OpticLift(AttachmentDef optic) => optic == null ? 0f : optic.Id == "att.sniper_scope" ? 0.048f : optic.Id == "att.holo_scope" ? 0.036f : 0.03f;

        /// <summary>The sight line actually used when aiming.</summary>
        public static float LineY(WeaponDefinition def, WeaponMods mods)
        {
            Sight s = For(def);
            AttachmentDef optic = Optic(def, mods);
            return optic != null ? s.RailY + OpticLift(optic) : s.LineY;
        }

        /// <summary>Aiming shows the full-screen scope (magnified, model hidden).</summary>
        public static bool Scoped(WeaponDefinition def, WeaponMods mods)
        {
            if (def == null || def.Kind != WeaponKind.Firearm) return false;
            if (For(def).BuiltInScope) return true;
            AttachmentDef optic = Optic(def, mods);
            return optic != null && optic.Id == "att.sniper_scope";
        }

        /// <summary>Zoom while aiming: scopes magnify a lot, the holo a little, everything else uses the weapon's own value.</summary>
        public static float AimFov(WeaponDefinition def, WeaponMods mods, float weaponMultiplier)
        {
            if (Scoped(def, mods)) return 0.3f;
            AttachmentDef optic = Optic(def, mods);
            if (optic != null && optic.Id == "att.holo_scope") return Mathf.Min(weaponMultiplier, 0.72f);
            if (optic != null && optic.Id == "att.red_dot") return Mathf.Min(weaponMultiplier, 0.85f);
            return weaponMultiplier;
        }
    }
}
