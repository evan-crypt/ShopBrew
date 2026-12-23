using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Build copy only
public class GillaWebMeshes : IProcessSceneWithReport
{
    private const float Close = 0.002f;
    private static readonly Regex LightString = new Regex("^Xmas_.*(Sock|Wire|Bulb|Glow)");

    private sealed class Shape
    {
        public Mesh mesh;
        public Vector3[] points;
        public Vector3[] normals;
        public Vector2[] uv;
        public Vector2[] lit;
        public int[] tris;
        public string extra;
    }

    public int callbackOrder { get { return 200; } }

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || report.summary.platform != BuildTarget.WebGL && report.summary.platform != BuildTarget.iOS) return;
        if (scene.name != GillaUpdateLighting.SceneName) return;
        if (GillaBuild.ForPhone) Debug.Log("[GillaWebMeshes] " + DropLights(scene));
        Debug.Log("[GillaWebMeshes] " + Share(scene));
    }

    // Phones lack the memory
    private static string DropLights(Scene scene)
    {
        int n = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || !LightString.IsMatch(f.sharedMesh.name)) continue;
                f.sharedMesh = null;
                n++;
            }
        }
        return n + " Christmas light strings left out";
    }

    public static string Share(Scene scene)
    {
        GillaUpdateLighting.Table table = GillaUpdateLighting.Table.Load();
        if (table == null) return "no lighting table: nothing shared";
        GillaUpdateLighting.Result found = GillaUpdateLighting.Match(scene, table);

        var free = new HashSet<Renderer>(found.unlit);
        for (int i = 0; i < found.renderers.Length; i++)
        {
            if (found.Placed(table, i)) free.Add(found.renderers[i]);
        }

        var groups = new Dictionary<int, List<Shape>>();
        var shapes = new Dictionary<Mesh, Shape>();
        var swaps = new Dictionary<Mesh, (Mesh to, Vector4 fit)>();
        var renderers = new List<MeshRenderer>();
        var fits = new List<Vector4>();
        var names = new List<string>();
        long saved = 0;

        foreach (Renderer any in free)
        {
            MeshRenderer r = any as MeshRenderer;
            MeshFilter f = r != null ? r.GetComponent<MeshFilter>() : null;
            Mesh mesh = f != null ? f.sharedMesh : null;
            if (mesh == null || mesh.blendShapeCount > 0) continue;
            if (!swaps.TryGetValue(mesh, out var swap))
            {
                swap = Match(mesh, groups);
                swaps[mesh] = swap;
                if (swap.to != mesh) saved += Size(mesh);
            }
            if (swap.to == mesh) continue;
            f.sharedMesh = swap.to;
            renderers.Add(r);
            fits.Add(swap.fit);
            names.Add(mesh.name);
        }

        int solid = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshCollider c in root.GetComponentsInChildren<MeshCollider>(true))
            {
                if (c.sharedMesh == null || !swaps.TryGetValue(c.sharedMesh, out var swap) || swap.to == c.sharedMesh) continue;
                c.sharedMesh = swap.to;
                solid++;
            }
        }

        GameObject go = new GameObject("GillaMeshShare");
        SceneManager.MoveGameObjectToScene(go, scene);
        GillaMeshShare share = go.AddComponent<GillaMeshShare>();
        share.renderers = renderers.ToArray();
        share.fits = fits.ToArray();
        share.names = names.ToArray();
        return renderers.Count + " objects and " + solid + " colliders share a mesh now, " + (saved >> 20) + " MB saved";
    }

    private static (Mesh, Vector4) Match(Mesh mesh, Dictionary<int, List<Shape>> groups)
    {
        Shape s = Read(mesh);
        int key = Key(s);
        if (!groups.TryGetValue(key, out List<Shape> list)) groups[key] = list = new List<Shape>();
        foreach (Shape k in list)
        {
            if (Same(k, s) && GetFit(k.lit, s.lit, out Vector4 fit)) return (k.mesh, fit);
        }
        list.Add(s);
        return (mesh, new Vector4(1f, 1f, 0f, 0f));
    }

    private static Shape Read(Mesh mesh)
    {
        Shape s = new Shape { mesh = mesh };
        using (Mesh.MeshDataArray all = MeshUtility.AcquireReadOnlyMeshData(mesh))
        {
            Mesh.MeshData d = all[0];
            int n = d.vertexCount;
            using (var a = new NativeArray<Vector3>(n, Allocator.Temp)) { d.GetVertices(a); s.points = a.ToArray(); }
            s.normals = new Vector3[0];
            if (d.HasVertexAttribute(VertexAttribute.Normal))
            {
                using (var a = new NativeArray<Vector3>(n, Allocator.Temp)) { d.GetNormals(a); s.normals = a.ToArray(); }
            }
            s.uv = GetUv(d, 0, n);
            s.lit = GetUv(d, 1, n);
            var tris = new List<int>();
            var extra = new System.Text.StringBuilder();
            for (int i = 0; i < d.subMeshCount; i++)
            {
                SubMeshDescriptor m = d.GetSubMesh(i);
                extra.Append(m.topology).Append(m.indexStart).Append('/').Append(m.indexCount).Append(';');
                using (var a = new NativeArray<int>(m.indexCount, Allocator.Temp)) { d.GetIndices(a, i); tris.AddRange(a.ToArray()); }
            }
            s.tris = tris.ToArray();
            foreach (VertexAttribute at in Enum.GetValues(typeof(VertexAttribute)))
            {
                if (at == VertexAttribute.TexCoord1 || at < VertexAttribute.Color || !d.HasVertexAttribute(at)) continue;
                if (at != VertexAttribute.TexCoord0) extra.Append(mesh.GetInstanceID());
            }
            s.extra = extra.ToString();
        }
        return s;
    }

    private static Vector2[] GetUv(Mesh.MeshData d, int channel, int n)
    {
        if (!d.HasVertexAttribute(VertexAttribute.TexCoord0 + channel)) return new Vector2[0];
        using (var a = new NativeArray<Vector2>(n, Allocator.Temp))
        {
            d.GetUVs(channel, a);
            return a.ToArray();
        }
    }

    private static int Key(Shape s)
    {
        int h = s.points.Length * 31 + s.extra.GetHashCode();
        foreach (int t in s.tris) h = unchecked(h * 31 + t);
        return h;
    }

    private static bool Same(Shape a, Shape b)
    {
        if (a.extra != b.extra || a.points.Length != b.points.Length || a.tris.Length != b.tris.Length) return false;
        if (a.normals.Length != b.normals.Length || a.uv.Length != b.uv.Length || a.lit.Length != b.lit.Length) return false;
        for (int i = 0; i < a.tris.Length; i++) if (a.tris[i] != b.tris[i]) return false;
        for (int i = 0; i < a.points.Length; i++) if ((a.points[i] - b.points[i]).sqrMagnitude > 1e-7f) return false;
        for (int i = 0; i < a.normals.Length; i++) if ((a.normals[i] - b.normals[i]).sqrMagnitude > 1e-3f) return false;
        for (int i = 0; i < a.uv.Length; i++) if ((a.uv[i] - b.uv[i]).sqrMagnitude > 4e-6f) return false;
        return true;
    }

    private static bool GetFit(Vector2[] from, Vector2[] to, out Vector4 fit)
    {
        fit = new Vector4(1f, 1f, 0f, 0f);
        if (from.Length == 0) return true;
        for (int k = 0; k < 2; k++)
        {
            int lo = 0, hi = 0;
            for (int i = 1; i < from.Length; i++)
            {
                if (from[i][k] < from[lo][k]) lo = i;
                if (from[i][k] > from[hi][k]) hi = i;
            }
            float wide = from[hi][k] - from[lo][k];
            float scale = wide > 1e-6f ? (to[hi][k] - to[lo][k]) / wide : 1f;
            float move = to[lo][k] - scale * from[lo][k];
            for (int i = 0; i < from.Length; i++)
            {
                if (Mathf.Abs(scale * from[i][k] + move - to[i][k]) > Close) return false;
            }
            fit[k] = scale;
            fit[k + 2] = move;
        }
        return true;
    }

    private static long Size(Mesh m)
    {
        long n = 0;
        for (int i = 0; i < m.vertexBufferCount; i++) n += (long)m.GetVertexBufferStride(i) * m.vertexCount;
        return n;
    }
}
