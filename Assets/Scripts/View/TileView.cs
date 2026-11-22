using System.Collections;
using UnityEngine;

namespace Mahjong
{
    /// <summary>One tile: rendered face + soft shadow + glow (selection / power / blast) + tint + ability badge.</summary>
    public class TileView : MonoBehaviour
    {
        public int Index;
        public SpriteRenderer Renderer;
        SpriteRenderer shadow, glow, tint, badge;
        Coroutine anim;
        bool vanishing;
        Vector3 restPos;
        int power = -1;
        Color glowColor;
        bool glowPulse;

        public bool Vanishing => vanishing;

        public static TileView Create(Transform parent)
        {
            var go = new GameObject("Tile");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<TileView>();
            v.Renderer = go.AddComponent<SpriteRenderer>();
            v.shadow = Child(go, "Shadow", TileArt.TileShadow);
            v.shadow.transform.localPosition = new Vector3(0.07f, -0.11f, 0);
            v.shadow.color = new Color(1, 1, 1, 0.75f);
            v.tint = Child(go, "Tint", TileArt.TileTint);
            v.glow = Child(go, "Glow", TileArt.TileGlow);
            v.badge = Child(go, "Badge", null);
            v.badge.transform.localPosition = new Vector3(TileArt.FaceWorldW / 2f - 0.16f, TileArt.FaceWorldH / 2f - 0.08f, 0);
            v.tint.enabled = v.glow.enabled = v.badge.enabled = false;
            return v;
        }

        static SpriteRenderer Child(GameObject parent, string name, Sprite sprite)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent.transform, false);
            sr.sprite = sprite;
            return sr;
        }

        /// <param name="order">tile sort order</param>
        /// <param name="layerBase">lowest sort order of this tile's layer (shadows go just under it)</param>
        public void Place(Vector3 pos, int order, int layerBase)
        {
            restPos = pos;
            if (anim == null) transform.localPosition = pos;
            Renderer.sortingOrder = order;
            shadow.sortingOrder = layerBase - 1;
            tint.sortingOrder = order + 1;
            glow.sortingOrder = order + 2;
            badge.sortingOrder = 20000 + order;
        }

        /// <summary>Visual state for this frame.</summary>
        public void SetLook(Color face, Color? glowCol, Color? tintCol, int powerAbility, bool buried)
        {
            Renderer.color = face;
            tint.enabled = tintCol.HasValue;
            if (tintCol.HasValue) tint.color = tintCol.Value;

            power = powerAbility;
            badge.enabled = powerAbility >= 0 && !vanishing;
            if (badge.enabled)
            {
                badge.sprite = TileArt.Badge((Ability)powerAbility);
                badge.transform.localScale = Vector3.one * (buried ? 0.9f : 1f);
            }

            if (glowCol.HasValue) { glowColor = glowCol.Value; glowPulse = false; }
            else if (powerAbility >= 0) { glowColor = TileArt.AbilityColors[powerAbility]; glowPulse = true; }
            glow.enabled = (glowCol.HasValue || powerAbility >= 0) && !vanishing;
            if (glow.enabled && !glowPulse) glow.color = glowColor;
        }

        void Update()
        {
            if (glow.enabled && glowPulse)
            {
                float a = 0.45f + 0.4f * Mathf.Sin(Time.time * 3.5f + Index * 0.7f);
                glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, a);
            }
        }

        public void Appear()
        {
            if (anim != null) { StopCoroutine(anim); anim = null; }
            vanishing = false;
            gameObject.SetActive(true);
            transform.localScale = Vector3.one;
            transform.localPosition = restPos;
            shadow.enabled = true;
        }

        public void Vanish(bool animate)
        {
            if (!gameObject.activeSelf || vanishing) return;
            if (anim != null) { StopCoroutine(anim); anim = null; }
            glow.enabled = badge.enabled = tint.enabled = false;
            if (!animate) { gameObject.SetActive(false); return; }
            vanishing = true;
            anim = StartCoroutine(VanishRoutine());
        }

        IEnumerator VanishRoutine()
        {
            const float dur = 0.25f;
            Color c = Renderer.color;
            Vector3 start = transform.localPosition;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                transform.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(k * Mathf.PI) - 0.35f * k);
                transform.localPosition = start + Vector3.up * 0.15f * k;
                Renderer.color = new Color(c.r, c.g, c.b, 1 - k);
                shadow.color = new Color(1, 1, 1, 0.75f * (1 - k));
                yield return null;
            }
            anim = null;
            vanishing = false;
            Renderer.color = c;
            shadow.color = new Color(1, 1, 1, 0.75f);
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
