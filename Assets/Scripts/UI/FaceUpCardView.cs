using System.Collections.Generic;
using HalliGalli.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HalliGalli.UI
{
    /// <summary>
    /// A player's single face-up card, shown as coloured fruit pips (placeholder until card art).
    /// When a new card is revealed it slides from the player's deck pile to this slot, landing
    /// with a random -10..+10 degree Z tilt.
    /// </summary>
    public class FaceUpCardView : MonoBehaviour
    {
        public Image cardBackground;
        public RectTransform pipContainer;
        public Image pipTemplate;
        public TMP_Text emptyText;
        public TMP_Text countText;
        [Tooltip("Where revealed cards slide from (the deck pile).")]
        public RectTransform deckOrigin;
        public float slideDuration = 0.3f;
        public float maxTilt = 10f;

        readonly List<Image> pips = new List<Image>();
        int lastCardId = int.MinValue;

        bool homeCaptured;
        Vector3 homeLocalPos;
        Vector3 fromLocalPos;
        float fromTilt, toTilt;
        float slideT = 1f;

        public void Show(CardData card)
        {
            int id = card == null ? -1 : card.cardId;
            if (id == lastCardId) return;
            bool animate = lastCardId != int.MinValue && id >= 0; // no slide on the first render
            lastCardId = id;

            bool has = card != null && !card.IsEmpty;
            cardBackground.color = has ? Color.white : new Color(1f, 1f, 1f, 0.08f);
            emptyText.gameObject.SetActive(!has);
            countText.gameObject.SetActive(has);

            int used = 0;
            if (has)
            {
                var sb = new System.Text.StringBuilder();
                for (int f = 0; f < FruitTypeExtensions.FruitTypeCount; f++)
                {
                    int c = card.GetCount((FruitType)f);
                    if (c <= 0) continue;
                    for (int k = 0; k < c; k++) GetPip(used++).color = FruitVisuals.GetColor((FruitType)f);
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append($"<color=#{FruitVisuals.Hex((FruitType)f)}>{c}</color>");
                }
                countText.text = sb.ToString();
            }
            for (int i = used; i < pips.Count; i++) pips[i].gameObject.SetActive(false);

            if (animate) StartSlide();
        }

        void StartSlide()
        {
            CaptureHome();
            fromTilt = transform.localEulerAngles.z;
            toTilt = Random.Range(-maxTilt, maxTilt);
            fromLocalPos = homeLocalPos;
            if (deckOrigin != null && transform.parent != null)
            {
                Vector3 deckWorld = deckOrigin.TransformPoint(deckOrigin.rect.center);
                fromLocalPos = transform.parent.InverseTransformPoint(deckWorld);
                fromTilt = 0f;
            }
            transform.SetAsLastSibling(); // slide above the deck pile
            slideT = 0f;
            ApplySlide(0f);
        }

        void CaptureHome()
        {
            if (homeCaptured) return;
            homeCaptured = true;
            homeLocalPos = transform.localPosition;
        }

        void Update()
        {
            if (slideT >= 1f) return;
            slideT = Mathf.Min(1f, slideT + Time.deltaTime / slideDuration);
            ApplySlide(slideT);
        }

        void ApplySlide(float t)
        {
            float e = 1f - Mathf.Pow(1f - t, 3f);           // ease-out cubic
            float flip = Mathf.Abs(Mathf.Cos(e * Mathf.PI)); // card turns over mid-flight (scaleX 1 -> 0 -> 1)
            transform.localPosition = Vector3.LerpUnclamped(fromLocalPos, homeLocalPos, e);
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(fromTilt, toTilt, e));
            float s = Mathf.Lerp(0.8f, 1f, e);
            transform.localScale = new Vector3(Mathf.Max(0.05f, flip) * s, s, 1f);
        }

        Image GetPip(int index)
        {
            while (pips.Count <= index) pips.Add(Instantiate(pipTemplate, pipContainer));
            pips[index].gameObject.SetActive(true);
            return pips[index];
        }
    }
}
