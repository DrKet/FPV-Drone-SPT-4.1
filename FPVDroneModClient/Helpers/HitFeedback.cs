using Comfort.Common;
using EFT.Ballistics;
using Systems.Effects;
using System;
using UnityEngine;

namespace FPVDroneModClient.Helpers
{
    // Small feedback when a drone is shot (George, 2026-12-20): the game's own bullet impact for the drone's material at
    // the hit point - sparks and the tink - and no decal. The recon drone used to just vanish when hit.
    public static class HitFeedback
    {
        public static void Sparks(DamageInfo damageInfo, Vector3 fallback)
        {
            try
            {
                Effects effects = Singleton<Effects>.Instance;
                if (effects == null)
                    return;

                MaterialType material = damageInfo.HittedBallisticCollider != null
                    ? damageInfo.HittedBallisticCollider.TypeOfMaterial
                    : MaterialType.None;
                Effects.Effect effect = material != MaterialType.None ? effects.Get(material) : null;
                effect ??= effects.Get(MaterialType.MetalThin);
                if (effect == null)
                    return;

                Vector3 point = damageInfo.HitPoint.sqrMagnitude > 0f ? damageInfo.HitPoint : fallback;
                Vector3 normal = damageInfo.HitNormal.sqrMagnitude > 0f ? damageInfo.HitNormal : Vector3.up;
                effect.Emit(point, normal, null, false, 1f);
            }
            catch (Exception ex)
            {
                Plugin.Logger?.LogWarning($"Drone hit feedback failed: {ex}");
            }
        }
    }
}
