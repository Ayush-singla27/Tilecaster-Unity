using System.Collections;
using UnityEngine;

namespace Mahjong
{
    public class TileView : MonoBehaviour
    {
        public int Index;
        public SpriteRenderer Renderer;
        SpriteRenderer ring, badge;
        Coroutine anim;
        bool vanishing;
        Vector3 restPos;
        int power = -1;
        float alpha = 1f;

        public bool Vanishing => vanishing;

        public static TileView Create(Transform parent)
        {
            var go = new GameObject("Tile");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<TileView>();
            v.Renderer = go.AddComponent<SpriteRenderer>();

            v.ring = new GameObject("PowerRing").AddComponent<SpriteRenderer>();
            v.ring.transform.SetParent(go.transform, false);
            v.ring.sprite = TileArt.PowerRing();
            v.ring.enabled = false;

            v.badge = new GameObject("PowerBadge").AddComponent<SpriteRenderer>();
            v.badge.transform.SetParent(go.transform, false);
            v.badge.transform.localPosition = new Vector3(TileArt.FaceWorldW / 2f - 0.29f, TileArt.FaceWorldH / 2f - 0.29f, 0);
            v.badge.enabled = false;
            return v;
        }

        public void Place(Vector3 pos, int order)
        {
            restPos = pos;
            if (anim == null) transform.localPosition = pos;
            Renderer.sortingOrder = order;
            ring.sortingOrder = order + 1;
            badge.sortingOrder = 20000 + order;   // badge always visible, even when the tile is buried
        }

        public void SetPower(int ability)
        {
            power = ability;
            bool on = ability >= 0 && !vanishing;
            ring.enabled = on;
            badge.enabled = on;
            if (on) badge.sprite = TileArt.AbilityIcon((Ability)ability);
        }

        public void SetLook(Color tint, float a, bool buried = false)
        {
            alpha = a;
            Renderer.color = new Color(tint.r, tint.g, tint.b, a);
            badge.color = new Color(1, 1, 1, a);
            badge.transform.localScale = Vector3.one * (buried ? 0.85f : 1f);
        }

        void Update()
        {
            if (!ring.enabled || power < 0) return;
            Color c = TileArt.AbilityColors[power];
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 4f + Index);
            ring.color = new Color(c.r, c.g, c.b, pulse * alpha);
        }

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
            ring.enabled = false; badge.enabled = false;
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

        /// <summary>Little pop when a tile changes kind (Wild relabel / shuffle).</summary>
        public void Pop()
        {
            if (anim != null || !gameObject.activeInHierarchy) return;
            anim = StartCoroutine(PopRoutine());
        }

        IEnumerator PopRoutine()
        {
            const float dur = 0.3f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                transform.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(t / dur * Mathf.PI));
                yield return null;
            }
            transform.localScale = Vector3.one;
            anim = null;
        }
    }
}
