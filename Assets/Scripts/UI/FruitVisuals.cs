using HalliGalli.Core;
using UnityEngine;

namespace HalliGalli.UI
{
    /// <summary>Placeholder fruit colours and labels until card art exists.</summary>
    public static class FruitVisuals
    {
        static readonly Color[] Colors =
        {
            new Color32(0xF7, 0xD3, 0x3C, 0xFF), // Banana
            new Color32(0xE8, 0x3A, 0x4A, 0xFF), // Strawberry
            new Color32(0x8E, 0x4D, 0xC8, 0xFF), // Grape
            new Color32(0xC6, 0xE0, 0x3A, 0xFF), // Lemon (lime-tinted so it reads apart from Banana)
            new Color32(0x4C, 0xB0, 0x50, 0xFF), // Apple
        };

        public static Color GetColor(FruitType fruit) => Colors[(int)fruit];
        public static string GetName(FruitType fruit) => fruit.ToString();
        public static string Hex(FruitType fruit) => ColorUtility.ToHtmlStringRGB(GetColor(fruit));
    }
}
