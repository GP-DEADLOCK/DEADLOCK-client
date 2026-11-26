using HalliGalli.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HalliGalli.UI
{
    /// <summary>
    /// Unity Input System bindings for the game table (active only while the table panel is shown):
    ///   Space            -> RingBell (local player)
    ///   Enter / Numpad   -> FlipCard (local player, on their turn)
    ///   1-8 (+ numpad)   -> DEBUG: RingBell as Player 1-8 (Editor / development builds, local simulator only)
    /// Actions are processed in the order the Input System delivers them, so pressing two keys in one
    /// frame produces two ring requests in key order. That is the interleaving the race tests need.
    /// </summary>
    public class GameInputController : MonoBehaviour
    {
        public BellButton bellButton;
        [Tooltip("Debug keys 1-8 ring for Players 1-8. Only active in the Editor or development builds.")]
        public bool enableDebugPlayerKeys = true;

        InputAction ringBell;
        InputAction flipCard;
        InputAction[] debugRing;

        public static bool DebugKeysAvailable => Application.isEditor || Debug.isDebugBuild;

        void Awake()
        {
            ringBell = new InputAction("RingBell", InputActionType.Button, "<Keyboard>/space");
            ringBell.performed += _ => bellButton.Press();

            flipCard = new InputAction("FlipCard", InputActionType.Button, "<Keyboard>/enter");
            flipCard.AddBinding("<Keyboard>/numpadEnter");
            flipCard.performed += _ => GameController.Instance?.RequestFlipCard();

            debugRing = new InputAction[GameRules.MaxPlayers];
            for (int i = 0; i < debugRing.Length; i++)
            {
                int playerId = i; // "Player 1" = playerId 0 (the local player in the simulator)
                var a = new InputAction($"DebugRingP{i + 1}", InputActionType.Button, $"<Keyboard>/{i + 1}");
                a.AddBinding($"<Keyboard>/numpad{i + 1}");
                a.performed += _ => DebugRing(playerId);
                debugRing[i] = a;
            }
        }

        void OnEnable()
        {
            ringBell.Enable();
            flipCard.Enable();
            if (enableDebugPlayerKeys && DebugKeysAvailable) foreach (var a in debugRing) a.Enable();
        }

        void OnDisable()
        {
            ringBell.Disable();
            flipCard.Disable();
            foreach (var a in debugRing) a.Disable();
        }

        void OnDestroy()
        {
            ringBell.Dispose();
            flipCard.Dispose();
            foreach (var a in debugRing) a.Dispose();
        }

        void DebugRing(int playerId)
        {
            var gc = GameController.Instance;
            if (gc == null || !gc.AllowsDebugImpersonation) return;
            var s = gc.CurrentState;
            if (s == null || s.FindPlayer(playerId) == null) return; // no such seat at this player count
            bellButton.Punch();
            gc.DebugRingBellAs(playerId);
        }
    }
}
