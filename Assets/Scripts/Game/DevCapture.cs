#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using UnityEngine;

namespace Mahjong
{
    /// <summary>Dev helper: saves the full Game view (board + UI) to a PNG at the end of a frame.</summary>
    public class DevCapture : MonoBehaviour
    {
        public static string LastPath;
        public static string LastProbe;

        /// <summary>From inside the frame loop, raycast the centre of every visible button and report which ones receive the tap.</summary>
        public static void ProbeButtons()
        {
            LastProbe = null;
            var go = new GameObject("DevProbe");
            go.AddComponent<DevCapture>().StartCoroutine(Probe(go));
        }

        static IEnumerator Probe(GameObject owner)
        {
            yield return new WaitForEndOfFrame();
            var es = UnityEngine.EventSystems.EventSystem.current;
            var sb = new System.Text.StringBuilder();
            int ok = 0, bad = 0;
            foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
            {
                if (!b.isActiveAndEnabled) continue;
                var rt = (RectTransform)b.transform;
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
                var ped = new UnityEngine.EventSystems.PointerEventData(es) { position = screen };
                var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                es.RaycastAll(ped, hits);
                var top = hits.Count > 0 ? hits[0].gameObject : null;
                var handler = top != null ? UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(top) : null;
                if (handler == b.gameObject) { ok++; sb.Append(b.name + " ok; "); }
                else { bad++; sb.Append(b.name + " BLOCKED by " + (top ? top.name : "nothing") + "; "); }
            }
            LastProbe = "screen " + Screen.width + "x" + Screen.height + " | ok " + ok + ", blocked " + bad + " | " + sb;
            Destroy(owner);
        }

        public static void Shot(string path, float maxSide = 900f)
        {
            var go = new GameObject("DevCapture");
            go.AddComponent<DevCapture>().StartCoroutine(Capture(go, path, maxSide));
        }

        static IEnumerator Capture(GameObject owner, string path, float maxSide)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            float scale = Mathf.Min(1f, maxSide / Mathf.Max(tex.width, tex.height));
            int w = Mathf.RoundToInt(tex.width * scale), h = Mathf.RoundToInt(tex.height * scale);
            var rt = RenderTexture.GetTemporary(w, h);
            Graphics.Blit(tex, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var small = new Texture2D(w, h, TextureFormat.RGB24, false);
            small.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            small.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, small.EncodeToPNG());
            LastPath = path;
            Destroy(tex); Destroy(small);
            Destroy(owner);
        }
    }
}
#endif
