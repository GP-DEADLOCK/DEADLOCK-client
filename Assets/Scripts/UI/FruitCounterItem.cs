using HalliGalli.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HalliGalli.UI
{
    public class FruitCounterItem : MonoBehaviour
    {
        public Image icon;
        public Image highlight;
        public TMP_Text nameText;
        public TMP_Text totalText;
        public TMP_Text setsText;

        FruitType fruit;
        int lastTotal = -1;
        float pulse;

        public void Setup(FruitType f)
        {
            fruit = f;
            icon.color = FruitVisuals.GetColor(f);
            nameText.text = FruitVisuals.GetName(f).ToUpperInvariant();
            if (highlight != null) highlight.color = new Color(1f, 0.84f, 0.29f, 0f);
        }

        public void Render(int total, int sets)
        {
            totalText.text = total.ToString();
            setsText.text = $"Sets {sets}";
            if (total != lastTotal && lastTotal >= 0) pulse = 1f;
            lastTotal = total;

            bool ready = total > 0 && total % GameRules.SetSize == 0;
            if (highlight != null) highlight.color = new Color(1f, 0.84f, 0.29f, ready ? 0.9f : 0f);
        }

        void Update()
        {
            if (pulse <= 0f) return;
            pulse = Mathf.Max(0f, pulse - Time.deltaTime * 4f);
            totalText.transform.localScale = Vector3.one * (1f + 0.35f * pulse);
        }
    }
}
