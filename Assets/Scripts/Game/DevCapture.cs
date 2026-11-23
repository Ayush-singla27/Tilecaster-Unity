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

        public static string LastLevelCheck = "";

        /// <summary>Loads each level on screen (one per frame pair) and checks every tile sits inside the board area.</summary>
        public static void CheckLevels(int from, int to)
        {
            LastLevelCheck = "running";
            var go = new GameObject("LevelCheck");
            go.AddComponent<DevCapture>().StartCoroutine(CheckRoutine(go, from, to));
        }

        static IEnumerator CheckRoutine(GameObject host, int from, int to)
        {
            var gc = Object.FindAnyObjectByType<Mahjong.GameController>();
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var cam = Camera.main;
            int ok = 0; float minTile = 999; var sb = new System.Text.StringBuilder();
            for (int n = from; n <= to; n++)
            {
                gc.StartLevel(n);
                yield return null; yield return null;
                var pos = (Vector3[])typeof(Mahjong.GameController).GetField("boardPos", bf).GetValue(gc);
                var root = (Transform)typeof(Mahjong.GameController).GetField("boardRoot", bf).GetValue(gc);
                float lo = 1, hi = 0, l = 1, r = 0;
                foreach (var p in pos)
                {
                    var v = cam.WorldToViewportPoint(root.TransformPoint(p));
                    lo = Mathf.Min(lo, v.y); hi = Mathf.Max(hi, v.y); l = Mathf.Min(l, v.x); r = Mathf.Max(r, v.x);
                }
                float tileW = 1.08f / (cam.orthographicSize * 2f * cam.aspect) * 390f;
                minTile = Mathf.Min(minTile, tileW);
                // tile centres must stay between the top bar (~16% from top) and the tray (~21% from bottom)
                if (l < 0.04f || r > 0.96f || lo < 0.21f || hi > 0.83f) sb.Append("L").Append(n).Append(string.Format(" x {0:0.00}-{1:0.00} y {2:0.00}-{3:0.00}; ", l, r, lo, hi));
                else ok++;
            }
            LastLevelCheck = "screen " + Screen.width + "x" + Screen.height + " | inside board area " + ok + "/" + (to - from + 1) +
                             " | smallest tile " + minTile.ToString("0") + " of 390 pt wide | " + sb;
            Destroy(host);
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
