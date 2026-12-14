using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Maakt tijdens het spel een plaatje van een collectible, door een kopie van het 3D-model
// even ver weg neer te zetten en er met een losse camera een foto van te maken.
// Zo heb je geen losse afbeeldingen nodig voor elk onderdeel.
public static class CollectibleIconRenderer
{
    private const int IconLayer = 31;                 // lege layer, alleen voor de foto
    private static readonly Vector3 StudioPosition = new Vector3(0f, -5000f, 0f);
    private static readonly Dictionary<string, RenderTexture> cache = new Dictionary<string, RenderTexture>();

    public static Texture GetIcon(string key, GameObject source, int size = 256)
    {
        if (source == null) return null;
        if (cache.TryGetValue(key, out var cached) && cached != null) return cached;

        var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { name = "Icon_" + key };
        rt.Create();

        GameObject copy = Object.Instantiate(source, StudioPosition, Quaternion.identity);
        GameObject camGO = new GameObject("IconCamera");
        try
        {
            if (!PrepareCopy(copy, out Bounds bounds))
                return null;

            var cam = camGO.AddComponent<Camera>();
            cam.enabled = false;
            cam.cullingMask = 1 << IconLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) * 1.15f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = bounds.extents.magnitude * 6f + 1f;

            // Schuin van voren en iets van boven, net als hoe je het in het spel ziet
            Vector3 dir = new Vector3(0.35f, 0.35f, -1f).normalized;
            cam.transform.position = bounds.center + dir * (bounds.extents.magnitude * 3f);
            cam.transform.LookAt(bounds.center);
            cam.targetTexture = rt;

            var request = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, request))
                RenderPipeline.SubmitRenderRequest(cam, request);
            else
                cam.Render();

            cam.targetTexture = null;
            cache[key] = rt;
            return rt;
        }
        finally
        {
            Object.Destroy(copy);
            Object.Destroy(camGO);
        }
    }

    // Haalt alles uit de kopie wat niet op de foto hoort of iets in het spel zou doen
    private static bool PrepareCopy(GameObject copy, out Bounds bounds)
    {
        bounds = new Bounds();

        foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
        foreach (var col in copy.GetComponentsInChildren<Collider>(true)) col.enabled = false;
        foreach (var rb in copy.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
        foreach (var ps in copy.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);

        // Rotatie van de draaiende onderdelen terugzetten, zodat elk plaatje er hetzelfde uitziet
        foreach (var rot in copy.GetComponentsInChildren<CollectibleRotator>(true))
            rot.transform.localRotation = Quaternion.identity;

        bool any = false;
        foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
        {
            r.gameObject.layer = IconLayer;
            if (IsBubble(r) || r is ParticleSystemRenderer)
            {
                r.enabled = false;
                continue;
            }
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;

            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return any;
    }

    // De doorzichtige bel om elk onderdeel heen laten we weg
    private static bool IsBubble(Renderer r)
    {
        foreach (var m in r.sharedMaterials)
        {
            if (m != null && m.name.Contains("Bublbe")) return true;
        }
        return false;
    }
}
