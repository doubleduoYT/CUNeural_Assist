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
