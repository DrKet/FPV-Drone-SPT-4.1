using EFT.Ballistics;
using UnityEngine;

namespace FPVDroneModClient.Helpers
{
    // George, 2026-12-20: the drones' bullet hitboxes a little bigger. Each one - body, battery, payload - is a convex
    // MeshCollider; its mesh is copied and its vertices pushed out around the hull's centre by Scale, which grows the
    // bullet target and the physics shape together. Safe to call again: a grown mesh keeps the suffix.
    public static class Hitbox
    {
        public const float Scale = 1.35f;
        private const string Grown = " (hitbox)";

        public static void Enlarge(BallisticCollider ballistic, float scale = Scale)
        {
            if (ballistic == null)
                return;

            foreach (MeshCollider hull in ballistic.GetComponents<MeshCollider>())
            {
                if (hull == null || hull.sharedMesh == null || hull.sharedMesh.name.EndsWith(Grown))
                    continue;

                Mesh original = hull.sharedMesh;
                Vector3[] vertices = original.vertices;
                Vector3 center = original.bounds.center;
                for (int i = 0; i < vertices.Length; i++)
                {
                    vertices[i] = center + (vertices[i] - center) * scale;
                }

                Mesh bigger = Object.Instantiate(original);
                bigger.name = original.name + Grown;
                bigger.hideFlags = HideFlags.HideAndDontSave;
                bigger.vertices = vertices;
                bigger.RecalculateBounds();
                hull.sharedMesh = bigger; // a convex hull is recooked from the new vertices
            }

            // Simple shapes, if a drone ever has them instead: the same growth around the centre.
            foreach (SphereCollider sphere in ballistic.GetComponents<SphereCollider>())
            {
                sphere.radius *= scale;
            }
            foreach (CapsuleCollider capsule in ballistic.GetComponents<CapsuleCollider>())
            {
                capsule.radius *= scale;
                capsule.height *= scale;
            }
            foreach (BoxCollider box in ballistic.GetComponents<BoxCollider>())
            {
                box.size *= scale;
            }
        }
    }
}
