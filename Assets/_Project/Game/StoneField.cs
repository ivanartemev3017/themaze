using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MazeRunner
{
    /// <summary>
    /// Every sculpted stone standing in the maze. Pieces share a handful of meshes; each one is shown in full detail
    /// only while it is large on the screen.
    /// </summary>
    public sealed class StoneField : MonoBehaviour
    {
        struct Piece { public MeshFilter F; public Mesh Near, Far; public Transform T; public bool Close; }
        readonly List<Piece> _all = new();
        int _next; Camera _cam;

        /// <summary>Stable pick for a place in the maze: the same maze always has the same stones.</summary>
        static int Hash(int a, int b, int c) { unchecked { int h = a * 73856093 ^ b * 19349663 ^ c * 83492791; h ^= h >> 13; h *= 1274126177; return (h ^ (h >> 16)) & 0x7fffffff; } }

        /// <summary>A wall centred on the parent's origin plus <paramref name="at"/>, running along X or Z.</summary>
        public MeshRenderer Wall(Transform parent, Vector3 at, bool vertical, ThemeAssets theme, int i, int j)
        {
            int h = Hash(i, j, vertical ? 1 : 2); var k = theme.Stone;
            return Add("Wall", parent, at, (vertical ? 90f : 0f) + (h / 7 % 2) * 180f, k.Walls, k.WallsFar, h, theme.WallSide);
        }

        public MeshRenderer Pillar(Transform parent, Vector3 at, ThemeAssets theme, int i, int j)
        {
            int h = Hash(i, j, 3); var k = theme.Stone;
            return Add("Pillar", parent, at, h / 7 % 4 * 90f, k.Pillars, k.PillarsFar, h, theme.WallSide);
        }

        MeshRenderer Add(string name, Transform parent, Vector3 at, float yaw, Mesh[] near, Mesh[] far, int pick, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            pick %= near.Length;
            var f = go.AddComponent<MeshFilter>(); f.sharedMesh = far[pick];
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _all.Add(new Piece { F = f, Near = near[pick], Far = far[pick], T = go.transform });
            return r;
        }

        void LateUpdate()
        {
            if (_cam == null) { _cam = App.I.Rig.Cam; Sweep(_all.Count); return; }
            Sweep(Mathf.Max(24, _all.Count / 6)); // the whole maze is looked over six times a second or so
        }

        void Sweep(int count)
        {
            // Half the height of the picture, in metres, at the distance of the stone: small = the stone is large on screen.
            float tan = Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad), limit = QualityGuard.Detail > 0.5f ? 9.2f : 6.0f;
            var eye = _cam.transform.position;
            for (int n = 0; n < count && _all.Count > 0; n++)
            {
                _next = (_next + 1) % _all.Count;
                var p = _all[_next]; if (p.T == null) continue;
                bool close = Vector3.Distance(p.T.position, eye) * tan < (p.Close ? limit * 1.1f : limit);
                if (close == p.Close) continue;
                p.Close = close; p.F.sharedMesh = close ? p.Near : p.Far; _all[_next] = p;
            }
        }
    }
}
