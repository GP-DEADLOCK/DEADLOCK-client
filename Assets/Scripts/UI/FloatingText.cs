using TMPro;
using UnityEngine;

namespace HalliGalli.UI
{
    /// <summary>
    /// Self-animating score popup ("+30", "+10 Bonus!", "-10"). Clone an inactive template with Spawn().
    /// It pops in, rises, fades and destroys itself.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class FloatingText : MonoBehaviour
    {
        public float duration = 1.1f;
        public float rise = 90f;

        TMP_Text label;
        RectTransform rt;
        Vector2 start;
        float t, delay, baseScale = 1f;
        Color color;

        public static FloatingText Spawn(FloatingText template, string text, Color color, Vector2 offset, float delay = 0f, float scale = 1f)
        {
            var ft = Instantiate(template, template.transform.parent);
            ft.gameObject.SetActive(true);
            ft.Init(text, color, template.GetComponent<RectTransform>().anchoredPosition + offset, delay, scale);
            return ft;
        }

        void Init(string text, Color c, Vector2 position, float startDelay, float scale)
        {
            label = GetComponent<TMP_Text>();
            rt = (RectTransform)transform;
            label.text = text;
            color = c;
            start = position;
            delay = startDelay;
            rt.anchoredPosition = start;
            baseScale = scale;
            transform.SetAsLastSibling();
            Apply(0f);
        }

        void Update()
        {
            if (delay > 0f) { delay -= Time.deltaTime; Apply(0f); return; }
            t += Time.deltaTime / duration;
            if (t >= 1f) { Destroy(gameObject); return; }
            Apply(t);
        }

        void Apply(float k)
        {
            if (delay > 0f) { label.color = new Color(color.r, color.g, color.b, 0f); return; }
            // pop: overshoot scale in the first 15%, then rise with ease-out and fade in the last 40%
            float pop = k < 0.15f ? Mathf.Lerp(0.6f, 1.25f, k / 0.15f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((k - 0.15f) / 0.15f));
            rt.localScale = new Vector3(pop * baseScale, pop * baseScale, 1f);
            float ease = 1f - (1f - k) * (1f - k);
            rt.anchoredPosition = start + new Vector2(0f, rise * ease);
            float a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
            label.color = new Color(color.r, color.g, color.b, a);
        }
    }
}
