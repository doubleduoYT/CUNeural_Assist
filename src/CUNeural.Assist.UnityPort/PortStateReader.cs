using CUNeural.Assist.UnityCommon;
using UnityEngine;

namespace CUNeural.Assist.UnityPort
{
    public sealed class PortStateReader : UnityStateReader
    {
        protected override bool Online => HGMultiplayerState.Enabled || HGExplorationClient.Active ||
                                          HGDirectMultiplayerV107.SessionActive;
        protected override bool ChatOpen => HGCommandChatOverlay.PopupOpen;
        protected override Vector3 Pointer => HGInput.mousePosition;

        protected override void ReadMinigame(CUNeural.Runtime.Observation.GameSnapshot s)
        {
            base.ReadMinigame(s);
            var mb = MinigameBase.main;
            if (!s.Minigame.Active || !(mb.currentMinigame is HGHandCrankMinigame) || !mb.spawnedMiniGame) return;
            // The port crank is centred. Only use the visible battery percentage.
            var label = mb.spawnedMiniGame.GetComponentInChildren<TMPro.TextMeshProUGUI>();
            if (!label || !label.isActiveAndEnabled) return;
            string text = label.text;
            if (text != null && text.StartsWith("BATTERY ") && text.EndsWith("%") && text.Length > 9 &&
                int.TryParse(text.Substring(8,text.Length - 9),out int charge) && charge >= 0 && charge <= 100)
            {
                s.Minigame.CrankCharge = charge / 100f;
                s.Minigame.CrankHandle = new CUNeural.Runtime.Math.Vec2(160,0);
            }
        }

        private readonly Collider2D[] nearby = new Collider2D[64];

        protected override bool CompatibilityGrab(Body body)
        {
            var compat = body.GetComponent<HGSevenClimbableCompat>();
            var up = KeyBinds.GetBind("up");
            if (!compat || !compat.isActiveAndEnabled || (up != KeyCode.W && up != KeyCode.UpArrow)) return false;
            int count = Physics2D.OverlapCircle(body.transform.position, 2.1f, new ContactFilter2D { useTriggers = Physics2D.queriesHitTriggers }, nearby);
            for (int i = 0; i < count; ++i)
            {
                if (nearby[i].transform == body.transform) continue;
                var name = nearby[i].gameObject.name.ToLowerInvariant();
                if (name.Contains("rope") || name.Contains("vine") || name.Contains("ladder") ||
                    name.Contains("hydreed") || name.Contains("mushroom")) return true;
            }
            return false;
        }
    }
}
