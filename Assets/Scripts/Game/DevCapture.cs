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
