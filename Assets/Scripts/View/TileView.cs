using System.Collections;
using UnityEngine;

namespace Mahjong
{
    public class TileView : MonoBehaviour
    {
        public int Index;
        public SpriteRenderer Renderer;
        Coroutine anim;
        bool vanishing;
        Vector3 restPos;

        public bool Vanishing => vanishing;

        public static TileView Create(Transform parent)
        {
            var go = new GameObject("Tile");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<TileView>();
            v.Renderer = go.AddComponent<SpriteRenderer>();
            return v;
        }

        public void Place(Vector3 pos, int order)
        {
            restPos = pos;
            if (anim == null) transform.localPosition = pos;
            Renderer.sortingOrder = order;
        }

        public void SetLook(Color tint, float alpha) => Renderer.color = new Color(tint.r, tint.g, tint.b, alpha);

        public void Appear()
        {
            if (anim != null) { StopCoroutine(anim); anim = null; }
            vanishing = false;
            gameObject.SetActive(true);
            transform.localScale = Vector3.one;
            transform.localPosition = restPos;
        }

        public void Vanish(bool animate)
        {
            if (!gameObject.activeSelf || vanishing) return;
            if (anim != null) { StopCoroutine(anim); anim = null; }
            if (!animate) { gameObject.SetActive(false); return; }
            vanishing = true;
            anim = StartCoroutine(VanishRoutine());
        }

        IEnumerator VanishRoutine()
        {
            const float dur = 0.22f;
            Color c = Renderer.color;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = 1 - t / dur;
                transform.localScale = Vector3.one * (0.55f + 0.45f * k);
                Renderer.color = new Color(c.r, c.g, c.b, c.a * k);
                yield return null;
            }
            anim = null;
            vanishing = false;
            gameObject.SetActive(false);
        }

        public void Shake()
        {
            if (anim != null || !gameObject.activeInHierarchy) return;
            anim = StartCoroutine(ShakeRoutine());
        }

        IEnumerator ShakeRoutine()
        {
            const float dur = 0.25f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                transform.localPosition = restPos + Vector3.right * Mathf.Sin(t * 60f) * 0.06f * (1 - t / dur);
                yield return null;
            }
            transform.localPosition = restPos;
            anim = null;
        }
    }
}
