using System.Collections;
using UnityEngine;

namespace Mahjong
{
    /// <summary>One tile: rendered face + soft shadow + glow (selection / power / blast) + tint + ability badge.</summary>
    public class TileView : MonoBehaviour
    {
        public int Index;
        public SpriteRenderer Renderer;
        SpriteRenderer shadow, glow, tint, badge, ice;
        bool thawing;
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
            v.ice = Child(go, "Ice", TileArt.Ice);
            v.ice.enabled = false;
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
            ice.sortingOrder = order + 1;
            glow.sortingOrder = order + 2;
            // The badge belongs to this tile's layer: tiles stacked on top cover it, so it can't look like theirs.
            badgeOrderInLayer = layerBase + 2990;   // above every tile of this layer, below the next layer up
            badgeOrderOnTop = 20000 + order;        // while aiming the Seeker every power tile is shown
            badge.sortingOrder = badgeOrderInLayer;
        }

        /// <summary>Visual state for this frame.</summary>
        int badgeOrderInLayer, badgeOrderOnTop;

        public void SetLook(Color face, Color? glowCol, Color? tintCol, int powerAbility, bool buried, bool frozen = false, bool revealBadge = false)
        {
            badge.sortingOrder = revealBadge ? badgeOrderOnTop : badgeOrderInLayer;
            Renderer.color = face;
            if (!thawing)
            {
                ice.enabled = frozen && !vanishing;
                ice.color = Color.white;
                ice.transform.localScale = Vector3.one;
            }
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
            glow.enabled = badge.enabled = tint.enabled = ice.enabled = false;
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

        /// <summary>Ice breaks: fades and swells away.</summary>
        public void Thaw()
        {
            if (!ice.enabled || !gameObject.activeInHierarchy) return;
            StartCoroutine(ThawRoutine());
        }

        IEnumerator ThawRoutine()
        {
            thawing = true;
            const float dur = 0.35f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                ice.color = new Color(1, 1, 1, 1 - k);
                ice.transform.localScale = Vector3.one * (1f + 0.25f * k);
                yield return null;
            }
            ice.enabled = false;
            ice.color = Color.white;
            ice.transform.localScale = Vector3.one;
            thawing = false;
        }

        /// <summary>Drop in from above at level start.</summary>
        public void DropIn(float delay)
        {
            if (anim != null) StopCoroutine(anim);
            anim = StartCoroutine(DropRoutine(delay));
        }

        IEnumerator DropRoutine(float delay)
        {
            transform.localScale = Vector3.one * 0.7f;
            transform.localPosition = restPos + Vector3.up * 0.8f;
            SetAlpha(0);
            for (float t = 0; t < delay; t += Time.deltaTime) yield return null;
            const float dur = 0.28f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur, e = 1 - (1 - k) * (1 - k) * (1 - k);
                transform.localPosition = restPos + Vector3.up * 0.8f * (1 - e);
                transform.localScale = Vector3.one * (0.7f + 0.3f * e + 0.06f * Mathf.Sin(k * Mathf.PI));
                SetAlpha(Mathf.Clamp01(k * 2.5f));
                yield return null;
            }
            transform.localPosition = restPos;
            transform.localScale = Vector3.one;
            SetAlpha(1);
            anim = null;
        }

        void SetAlpha(float a)
        {
            var c = Renderer.color; Renderer.color = new Color(c.r, c.g, c.b, a);
            shadow.color = new Color(1, 1, 1, 0.75f * a);
            var b = badge.color; badge.color = new Color(b.r, b.g, b.b, a);
            ice.color = new Color(1, 1, 1, a);
        }

        /// <summary>Matched tiles slide toward each other before vanishing.</summary>
        public void VanishToward(Vector3 target)
        {
            if (!gameObject.activeSelf || vanishing) return;
            if (anim != null) { StopCoroutine(anim); anim = null; }
            glow.enabled = badge.enabled = tint.enabled = ice.enabled = false;
            vanishing = true;
            anim = StartCoroutine(SlideRoutine(target));
        }

        IEnumerator SlideRoutine(Vector3 target)
        {
            Vector3 start = transform.localPosition;
            Vector3 end = Vector3.Lerp(start, target, 0.35f);
            Color c = Renderer.color;
            const float dur = 0.24f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                transform.localPosition = Vector3.Lerp(start, end, 1 - (1 - k) * (1 - k));
                transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(k * Mathf.PI) - 0.4f * k * k);
                Renderer.color = new Color(c.r, c.g, c.b, k < 0.6f ? 1 : 1 - (k - 0.6f) / 0.4f);
                shadow.color = new Color(1, 1, 1, 0.75f * (1 - k));
                yield return null;
            }
            anim = null;
            vanishing = false;
            Renderer.color = new Color(c.r, c.g, c.b, 1);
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
