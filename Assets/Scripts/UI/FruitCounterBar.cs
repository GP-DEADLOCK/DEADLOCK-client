using HalliGalli.Core;
using TMPro;
using UnityEngine;

namespace HalliGalli.UI
{
    public class FruitCounterBar : MonoBehaviour
    {
        public FruitCounterItem[] items = new FruitCounterItem[FruitTypeExtensions.FruitTypeCount];
        public TMP_Text bellPermissionsText;

        void Awake()
        {
            for (int i = 0; i < items.Length; i++) items[i].Setup((FruitType)i);
        }

        public void Render(GameStateSnapshot s)
        {
            int active = s.ActiveFruitCount;
            for (int i = 0; i < items.Length; i++)
            {
                bool on = i < active;
                items[i].gameObject.SetActive(on);
                if (on) items[i].Render(s.fruitTotals[i], s.completedSets[i]);
            }

            int perms = s.remainingBellPermissions;
            bellPermissionsText.text = perms > 0
                ? $"<size=42%>BELL PERMISSIONS</size>\n<color=#FFD54A>{perms}</color>"
                : "<size=42%>BELL PERMISSIONS</size>\n<color=#5C6779>0</color>";
        }
    }
}
