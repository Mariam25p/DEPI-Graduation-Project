using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ForestEscape.EditorTools
{
    /// <summary>
    /// Renders each guardian statue to a transparent icon (Resources/UI/statue_N.png) used by the riddle UI,
    /// plus a 4-side preview strip (Generated/Previews) to check each statue's orientation.
    /// Runs automatically once after this script is installed, and during Build Level 1.
    /// </summary>
    [InitializeOnLoad]
    public static class StatueIcons
    {
        const string IconDir = "Assets/ForestEscape/Resources/UI";
        const string PreviewDir = "Assets/ForestEscape/Generated/Previews";
        const string Flag = "Library/ForestEscape_statue_icons_v3.flag";
        const int Layer = 31;

        static StatueIcons()
        {
            EditorApplication.delayCall += () =>
            {
                if (File.Exists(Flag) || EditorApplication.isPlayingOrWillChangePlaymode) return;
                try { File.WriteAllText(Flag, "done"); RenderAll(); }
                catch (System.Exception e) { Debug.LogWarning("[ForestEscape] Statue icons: " + e.Message); }
            };
        }

        [MenuItem("Forest Escape/Tools/Render Statue Icons")]
        public static void RenderAll()
        {
            BuilderUtil.EnsureFolder(PreviewDir);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;

            var lightGo = new GameObject("IconLight") { hideFlags = HideFlags.HideAndDontSave };
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.color = new Color(1f, 0.96f, 0.9f);
            lightGo.transform.rotation = Quaternion.Euler(35f, 160f, 0f);
            var fillGo = new GameObject("IconFill") { hideFlags = HideFlags.HideAndDontSave };
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.5f;
            fill.color = new Color(0.7f, 0.9f, 1f);
            fillGo.transform.rotation = Quaternion.Euler(20f, -30f, 0f);

            var camGo = new GameObject("IconCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.cullingMask = 1 << Layer;
            cam.fieldOfView = 28f;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = false;

            try
            {
                for (int e = 0; e < 4; e++)
                {
                    var origin = new Vector3(0, -2000f, 0);
                    var model = BuilderUtil.PlaceModel(GuardianDefs.Models[e], "IconModel", null, origin, 0f, 2f, BuilderUtil.Fit.Height,
                        2.6f, true, false, GuardianDefs.ModelEuler[e]);
                    model.hideFlags = HideFlags.HideAndDontSave;
                    GuardianDefs.ApplyMaterial(model, e);
                    BuilderUtil.SetLayerRecursive(model, Layer);
                    var b = BuilderUtil.RendererBounds(model);

                    // the icon: a 3/4 view from the front
                    var icon = Shoot(cam, b, 22f, 12f, 256, true);
                    File.WriteAllBytes(IconDir + "/statue_" + e + ".png", icon.EncodeToPNG());
                    Object.DestroyImmediate(icon);

                    // orientation check: from front (+Z), right (+X), back, left
                    var strip = new Texture2D(4 * 192, 192, TextureFormat.RGBA32, false);
                    for (int v = 0; v < 4; v++)
                    {
                        var view = Shoot(cam, b, v * 90f, 8f, 192, false);
                        strip.SetPixels(v * 192, 0, 192, 192, view.GetPixels());
                        Object.DestroyImmediate(view);
                    }
                    strip.Apply();
                    File.WriteAllBytes(PreviewDir + "/statue_" + e + "_views.png", strip.EncodeToPNG());
                    Object.DestroyImmediate(strip);
                    Object.DestroyImmediate(model);
                }
            }
            finally
            {
                RenderSettings.fog = fog;
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(lightGo);
                Object.DestroyImmediate(fillGo);
            }
            AssetDatabase.Refresh();
            for (int e = 0; e < 4; e++)
                AssetDatabase.ImportAsset(IconDir + "/statue_" + e + ".png", ImportAssetOptions.ForceUpdate);
            Debug.Log("[ForestEscape] Statue icons rendered.");
        }

        /// <summary>Renders the bounds from a yaw angle (0 = in front, on +Z). Transparent uses black/white difference matting.</summary>
        static Texture2D Shoot(Camera cam, Bounds b, float yaw, float pitch, int size, bool transparent)
        {
            float dist = b.extents.magnitude / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
            Quaternion rot = Quaternion.Euler(pitch, yaw + 180f, 0f);
            cam.transform.position = b.center - rot * Vector3.forward * dist;
            cam.transform.rotation = rot;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = dist * 3f;

            if (!transparent) return Grab(cam, size, new Color(0.32f, 0.36f, 0.38f, 1f));
            var black = Grab(cam, size, Color.black);
            var white = Grab(cam, size, Color.white);
            var pb = black.GetPixels();
            var pw = white.GetPixels();
            var outp = new Color[pb.Length];
            for (int i = 0; i < pb.Length; i++)
            {
                float a = 1f - ((pw[i].r - pb[i].r) + (pw[i].g - pb[i].g) + (pw[i].b - pb[i].b)) / 3f;
                a = Mathf.Clamp01(a);
                outp[i] = a > 0.004f ? new Color(pb[i].r / a, pb[i].g / a, pb[i].b / a, a) : new Color(0, 0, 0, 0);
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels(outp);
            tex.Apply();
            Object.DestroyImmediate(black);
            Object.DestroyImmediate(white);
            return tex;
        }

        static Texture2D Grab(Camera cam, int size, Color bg)
        {
            var rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            cam.backgroundColor = bg;
            cam.targetTexture = rt;
            var req = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
            else cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }
    }
}
