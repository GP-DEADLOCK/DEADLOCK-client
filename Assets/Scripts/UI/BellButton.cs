using HalliGalli.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HalliGalli.UI
{
    /// <summary>
    /// Central bell. Press() = local RingBell (click or Space via GameInputController).
    /// It punches on every press, and on every BellResult it flashes green (score), yellow (null/expired) or red (penalty)
    /// and spawns floating score popups.
    /// </summary>
    public class BellButton : MonoBehaviour
    {
        public Button button;
        public RectTransform bellVisual;
        public Image ringEffect;
        [Tooltip("Graphic tinted by the result flash (the bell dome).")]
        public Image flashTarget;
        [Tooltip("Inactive TMP text with FloatingText, cloned for each popup.")]
        public FloatingText popupTemplate;
        public float punchScale = 0.82f;

        public static readonly Color ScoreGreen = new Color(0.35f, 0.95f, 0.45f);
        public static readonly Color NullYellow = new Color(1f, 0.86f, 0.25f);
        public static readonly Color PenaltyRed = new Color(1f, 0.32f, 0.32f);

        Color baseColor;
        Color flashColor;
        float punch, ring, flash;

        void Awake()
        {
            button.onClick.AddListener(Press);
            if (flashTarget != null) baseColor = flashTarget.color;
        }

        public void Press()
        {
            if (!button.interactable) return;
            Punch();
            ClearUiSelection(); // keep Space/Enter from also "submitting" a selected button
            GameController.Instance?.RequestRingBell();
        }

        /// <summary>Visual press only (debug keys use it too).</summary>
        public void Punch() => punch = 1f;

        public void SetInteractable(bool value) => button.interactable = value;

        /// <summary>
        /// Feedback for a judged ring. The bell flashes for every player's result. Popups over the bell appear only
        /// for your own rings (other players' scores pop over their seats, so the bell area stays readable).
        /// </summary>
        public void ShowResult(BellResult r, bool isLocal)
        {
            if (r.IsScore)
            {
                Flash(ScoreGreen);
                ring = 1f;
                if (!isLocal) return;
                FloatingText.Spawn(popupTemplate, $"+{r.rankPoints}", ScoreGreen, Jitter());
                if (r.bonus > 0)
                    FloatingText.Spawn(popupTemplate, $"+{r.bonus} Bonus!", new Color(0.5f, 1f, 0.95f), Jitter() + new Vector2(0, -46), 0.18f, 0.85f);
            }
            else if (r.IsPenalty)
            {
                Flash(PenaltyRed);
                if (isLocal) FloatingText.Spawn(popupTemplate, r.scoreDelta.ToString(), PenaltyRed, Jitter());
            }
            else
            {
                Flash(NullYellow);
                if (isLocal) FloatingText.Spawn(popupTemplate, r.outcome == HitOutcome.StaleVersion ? "+0 Too late" : "+0", NullYellow, Jitter(), 0f, 0.8f);
            }
        }

        void Flash(Color c)
        {
            flashColor = c;
            flash = 1f;
            ringEffect.color = new Color(c.r, c.g, c.b, ringEffect.color.a);
        }

        static Vector2 Jitter() => new Vector2(Random.Range(-60f, 60f), Random.Range(-10f, 10f));

        void Update()
        {
            if (punch > 0f)
            {
                punch = Mathf.Max(0f, punch - Time.deltaTime * 6f);
                float s = Mathf.Lerp(1f, punchScale, Mathf.Sin(punch * Mathf.PI));
                bellVisual.localScale = new Vector3(s, s, 1f);
                bellVisual.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(punch * 18f) * 8f * punch);
            }

            if (flash > 0f)
            {
                flash = Mathf.Max(0f, flash - Time.deltaTime * 2.5f);
                if (flashTarget != null) flashTarget.color = Color.Lerp(baseColor, flashColor, flash);
            }

            if (ring > 0f)
            {
                ring = Mathf.Max(0f, ring - Time.deltaTime * 2.2f);
                ringEffect.rectTransform.localScale = Vector3.one * (1f + (1f - ring) * 0.8f);
                var c = ringEffect.color; c.a = ring * 0.8f; ringEffect.color = c;
            }
        }

        public static void ClearUiSelection()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
