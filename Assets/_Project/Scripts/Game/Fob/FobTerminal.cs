using Deadfall.Core;
using Deadfall.Combat;
using Deadfall.Rules.Progression;
using UnityEngine;

namespace Deadfall.Game
{
    /// <summary>A facility console in FOB Halcyon. Interact (F) opens the FOB screen on that facility's tab.</summary>
    public sealed class FobTerminal : MonoBehaviour, IInteractable
    {
        public FacilityId Facility;
        internal FobPresence Presence;
        private FacilityMotion _motion;
        private Transform _keyboard;
        private Transform[] _displays, _shutters;
        private Vector3 _keyboardRest;
        private float _desk, _board;

        internal void BindModel(Transform model, bool wide)
        {
            string prefix = wide ? "fob_booth_fit-" : "fob_booth-";
            _keyboard = model.Find(prefix + "Keyboard");
            if (_keyboard == null) return;
            _motion = new FacilityMotion(model, Facility);
            _keyboardRest = _keyboard.localPosition;
            _displays = new Transform[wide ? 2 : 1];
            for (int i = 0; i < _displays.Length; i++) _displays[i] = model.Find(prefix + "Display" + i);
            _shutters = new Transform[10];
            for (int i = 0; i < _shutters.Length; i++)
                _shutters[i] = model.Find(prefix + "Shutter" + (i < 5 ? "-1_" : "1_") + i % 5);
            PoseDesk();
        }

        private void LateUpdate()
        {
            if (_keyboard == null) return;
            bool usingDesk = FobPanel.IsUsing(this) || (Presence != null && Presence.Occupied(Facility));
            var player = PlayerIdentity.Local;
            // The live facility board must be readable before use, including at locked booths.
            bool near = player != null && (player.transform.position - transform.position).sqrMagnitude <= 36f;
            float board = Mathf.MoveTowards(_board, near || usingDesk ? 1f : 0f, Time.unscaledDeltaTime / .65f);
            if (board != _board)
            {
                _board = board;
                float travel = Mathf.SmoothStep(0f, .7f, board);
                for (int i = 0; i < _shutters.Length; i++)
                {
                    Transform leaf = _shutters[i];
                    if (leaf == null) continue;
                    int row = i % 5;
                    Vector3 p = leaf.localPosition;
                    float offset = Mathf.Min(.755f + row * .008f, (row + .5f) * .14f + travel);
                    p.y = 2.2f + (i < 5 ? -offset : offset);
                    leaf.localPosition = p;
                }
            }
            float desk = Mathf.MoveTowards(_desk, usingDesk ? 1f : 0f, Time.unscaledDeltaTime / .72f);
            if (desk != 0 || _desk != 0) _motion.Pose(desk);
            if (desk == _desk) return;
            _desk = desk;
            PoseDesk();
        }

        private void PoseDesk()
        {
            for (int i = 0; i < _displays.Length; i++)
                if (_displays[i] != null)
                    _displays[i].localRotation = Quaternion.Euler(Mathf.SmoothStep(-77f, -12f, (_desk - i * .1f) / .8f), 0, 0);
            _keyboard.localPosition = _keyboardRest + Vector3.forward * Mathf.SmoothStep(0f, .236f, (_desk - .28f) / .72f);
        }

        private void OnDisable()
        {
            if (FobPanel.IsUsing(this)) FobPanel.Close();
        }

        public string InteractPrompt(GameObject player)
        {
            PlayerProfile p = ProfileService.Profile;
            int level = p != null ? p.OperatorLevel : 1;
            if (!Facilities.IsOpen(Facility, level)) return $"{Facilities.Name(Facility)} (opens at operator level {Facilities.UnlockLevel(Facility)})";
            return $"Use {Facilities.Name(Facility)}";
        }

        public bool CanInteract(GameObject player)
        {
            PlayerProfile p = ProfileService.Profile;
            return isActiveAndEnabled && p != null && Facilities.IsOpen(Facility, p.OperatorLevel) && !UiModal.Active;
        }

        public void Interact(GameObject player) => FobPanel.Open(this);
    }
}
