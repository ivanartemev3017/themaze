using System.IO;
using UnityEditor;
using UnityEngine;

namespace MazeRunner.EditorTools
{
    /// <summary>Turns the stones sculpted by Tools/build_stone.py into mesh assets.</summary>
    public static class StoneImporter
    {
        const string Source = "Tools/stone/", Target = "Assets/_Project/Art/Stone/";

        public static StoneKit Kit(string theme)
        {
            return new StoneKit
            {
                Walls = Set($"{theme}_wall", ""), WallsFar = Set($"{theme}_wall", "_far"),
                Pillars = Set($"{theme}_pillar", ""), PillarsFar = Set($"{theme}_pillar", "_far"),
                Rubble = Set($"{theme}_rubble", "", readable: true),
            };
        }

        static Mesh[] Set(string name, string tail, bool readable = false)
        {
            var list = new System.Collections.Generic.List<Mesh>();
            for (int i = 0; File.Exists($"{Source}{name}{i}{tail}.bin"); i++) list.Add(Load($"{name}{i}{tail}", readable));
            return list.ToArray();
        }

        static Mesh Load(string name, bool readable)
        {
            string from = Source + name + ".bin", to = Target + name + ".asset";
            var have = AssetDatabase.LoadAssetAtPath<Mesh>(to);
            if (have != null && File.GetLastWriteTimeUtc(to) > File.GetLastWriteTimeUtc(from)) return have;
            using var r = new BinaryReader(File.OpenRead(from));
            int nv = r.ReadInt32(), nt = r.ReadInt32();
            Vector3[] v = new Vector3[nv], n = new Vector3[nv], pivot = new Vector3[nv];
            var t = new Vector4[nv]; var uv = new Vector2[nv]; var c = new Color32[nv];
            for (int i = 0; i < nv; i++)
            {
                v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                n[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                t[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                float cap = r.ReadSingle(), ao = r.ReadSingle();
                c[i] = new Color32((byte)(cap * 255f), (byte)(ao * 255f), 0, 255);
                pivot[i] = new Vector3(0f, 0f, 1f);
            }
            var tri = new int[nt * 3];
            for (int i = 0; i < tri.Length; i++) tri[i] = r.ReadInt32();
            var m = have != null ? have : new Mesh();
            m.Clear(); m.name = name;
            m.vertices = v; m.normals = n; m.tangents = t; m.uv = uv; m.SetUVs(1, pivot); m.colors32 = c; m.triangles = tri;
            m.RecalculateBounds();
            MeshUtility.Optimize(m);
            if (!readable) m.UploadMeshData(true);
            if (have == null) AssetDatabase.CreateAsset(m, to); else EditorUtility.SetDirty(m);
            return m;
        }
    }
}
