using System.Collections.Generic;
using UnityEngine;

// Undoes UV sharing
public class GillaMeshShare : MonoBehaviour
{
    public MeshRenderer[] renderers;
    public Vector4[] fits;
    public string[] names;

    private static readonly Dictionary<Renderer, int> at = new Dictionary<Renderer, int>();
    private static GillaMeshShare current;
    private static int looked = -1;

    private static bool Find(Renderer r, out int i)
    {
        i = -1;
        if (current == null)
        {
            if (looked == Time.frameCount) return false;
            looked = Time.frameCount;
            at.Clear();
            current = FindAnyObjectByType<GillaMeshShare>(FindObjectsInactive.Include);
            if (current == null) return false;
            for (int n = 0; n < current.renderers.Length; n++)
            {
                if (current.renderers[n] != null) at[current.renderers[n]] = n;
            }
        }
        return r != null && at.TryGetValue(r, out i);
    }

    public static string NameOf(Renderer r, Mesh mesh)
    {
        if (Find(r, out int i)) return current.names[i];
        return mesh != null ? mesh.name : "";
    }

    public static Vector4 Fit(Renderer r, Vector4 so)
    {
        if (!Find(r, out int i)) return so;
        Vector4 f = current.fits[i];
        return new Vector4(so.x * f.x, so.y * f.y, so.x * f.z + so.z, so.y * f.w + so.w);
    }
}
