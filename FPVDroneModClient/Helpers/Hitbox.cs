using EFT.Ballistics;
using FPVDroneModClient.Components.Base;
using UnityEngine;

namespace FPVDroneModClient.Helpers
{
    // A bot's drone gets an extra box for bullets (George, 2026-12-20). The drones' own hulls are left alone: their
    // meshes can't be read, so growing them (834e4ab) left the drones with no collider at all. The box is a child of
    // the body's ballistic collider object, where the game's bullets look for it (Shot.TryGetBallisticCollider).
    public static class Hitbox
    {
        private const string BoxName = "BulletBox";

        public static void AddBulletBox(BaseDroneController drone)
        {
            if (!drone || Find(drone) != null)
                return;

            Transform body = drone.transform.Find("DroneBody");
            BallisticCollider ballistic = body ? body.GetComponent<BallisticCollider>() : null;
            if (!ballistic)
                ballistic = drone.BallisticCollider;
            MeshCollider hull = ballistic ? ballistic.GetComponent<MeshCollider>() : null;
            if (!hull || !hull.sharedMesh)
            {
                Plugin.Logger?.LogWarning("No hull on the drone's body: no bullet box");
                return;
            }

            var holder = new GameObject(BoxName);
            holder.transform.SetParent(ballistic.transform, false);
            holder.layer = LayerMask.NameToLayer("Deadbody");
            BoxCollider box = holder.AddComponent<BoxCollider>();
            Bounds bounds = hull.sharedMesh.bounds; // readable even when the vertices aren't
            box.center = bounds.center;
            box.size = ViewRules.HitboxSize(bounds.size, ballistic.transform.lossyScale);
            // A trigger doesn't collide with anything, so the drone flies as before; bullets must be able to hit it.
            box.isTrigger = Physics.queriesHitTriggers;

            Vector3 world = Vector3.Scale(box.size, ballistic.transform.lossyScale);
            Plugin.Logger?.LogInfo($"Bullet box on a bot's drone: {world.x:F2} x {world.y:F2} x {world.z:F2} m, trigger {box.isTrigger}");
        }

        // The local player took the drone: back to its own shape.
        public static void RemoveBulletBox(BaseDroneController drone)
        {
            Transform box = drone ? Find(drone) : null;
            if (box != null)
                Object.Destroy(box.gameObject);
        }

        private static Transform Find(BaseDroneController drone)
        {
            foreach (Transform child in drone.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == BoxName)
                    return child;
            }
            return null;
        }
    }
}
