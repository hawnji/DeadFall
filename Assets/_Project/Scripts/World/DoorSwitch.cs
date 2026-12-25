using System;
using Deadfall.Core;
using Deadfall.Rules.World;
using UnityEngine;

namespace Deadfall.World
{
    /// <summary>
    /// The control that opens a <see cref="DoorLock.Switch"/> or <see cref="DoorLock.Power"/> door: a security switch
    /// on a wall, or a power relay cabinet. The map session decides what using it does and keeps peers in step.
    /// </summary>
    public sealed class DoorSwitch : MonoBehaviour, IInteractable
    {
        private Renderer _lamp;
        private Material _lampMat;
        private Transform _lever;
        private Transform[] _handles;
        private Renderer _panel;
        private int _readySlot = -1, _stopSlot = -1;
        private float _motion, _duration;
        private bool _restored;

        public int ConnectionIndex { get; private set; }
        public DoorLock Kind { get; private set; }
        public bool Used { get; private set; }

        public static Func<DoorSwitch, GameObject, string> PromptFor;
        public static Action<DoorSwitch, GameObject> Use;

        public static DoorSwitch Create(int connection, DoorLock kind, Vector3 floorPoint, float yaw, Material body, Transform parent)
        {
            var root = new GameObject(kind == DoorLock.Power ? $"PowerRelay #{connection}" : $"SecuritySwitch #{connection}");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(floorPoint, Quaternion.Euler(0f, yaw, 0f));
            var s = root.AddComponent<DoorSwitch>();
            s.ConnectionIndex = connection;
            s.Kind = kind;
            GameObject model;
            if (kind == DoorLock.Power)
            {
                GameObject cabinet = Part(root.transform, new Vector3(0f, 0.8f, 0f), new Vector3(1.3f, 1.6f, 0.7f), body, true);
                GameObject lid = Part(root.transform, new Vector3(0f, 1.62f, 0f), new Vector3(1.4f, 0.06f, 0.8f), body, false);
                model = ModelLibrary.Skin(cabinet, "prop_relay", body.color);
                if (model != null) lid.GetComponent<Renderer>().enabled = false;
                s._lamp = Part(root.transform, new Vector3(0f, 1.2f, 0.36f), new Vector3(0.5f, 0.3f, 0.04f), null, false).GetComponent<Renderer>();
            }
            else
            {
                model = ModelLibrary.Skin(Part(root.transform, new Vector3(0f, 1.3f, 0f), new Vector3(0.7f, 0.9f, 0.2f), body, true), "prop_switch", body.color);
                s._lever = Part(root.transform, new Vector3(0f, 1.4f, 0.16f), new Vector3(0.1f, 0.45f, 0.1f), body, false).transform;
                s._lever.localRotation = Quaternion.Euler(35f, 0f, 0f);
                s._lamp = Part(root.transform, new Vector3(0f, 1.0f, 0.11f), new Vector3(0.18f, 0.12f, 0.04f), null, false).GetComponent<Renderer>();
            }
            if (model != null) s.Bind(model.transform);
            else
            {
                s._lampMat = RuntimeMaterials.CreateLit(new Color(0.9f, 0.2f, 0.15f));
                s._lamp.sharedMaterial = s._lampMat;
            }
            InteractGlow.Add(s.gameObject, InteractGlow.Objectives, () => !s.Used);
            return s;
        }

        private static GameObject Part(Transform parent, Vector3 local, Vector3 size, Material m, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            if (!collider) UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            if (m != null) go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        private void OnDestroy() { if (_lampMat != null) Destroy(_lampMat); }

        private void Bind(Transform model)
        {
            bool relay = Kind == DoorLock.Power;
            _lamp.enabled = false;
            if (_lever != null) _lever.GetComponent<Renderer>().enabled = false;
            _handles = new Transform[relay ? 3 : 1];
            for (int i = 0; i < _handles.Length; i++)
                _handles[i] = MapPropMotion.Pivot(model, relay ? "Breaker" + i : "Handle", model.parent.localScale);
            _panel = model.GetComponent<Renderer>();
            var mats = _panel.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i].name == (relay ? "Model G_F08914" : "Model C_194C2F")) _readySlot = i;
                if (!relay && mats[i].name == "Model G_FF2912") _stopSlot = i;
            }
            // Use an emissive material for both lamps. Colors remain per renderer.
            if (!relay && _readySlot >= 0 && _stopSlot >= 0)
            {
                mats[_readySlot] = mats[_stopSlot];
                _panel.sharedMaterials = mats;
            }
            Pose();
            Lights();
        }

        private void Lights()
        {
            Color green = new Color(.25f, .9f, .35f);
            Color red = new Color(.9f, .08f, .04f);
            bool relay = Kind == DoorLock.Power;
            bool ready = relay ? _restored : Used;
            Color color = ready ? green : Used ? new Color(1, .46f, .04f) : red;
            if (_lampMat != null) _lampMat.color = color;
            if (_panel == null) return;
            var block = new MaterialPropertyBlock();
            void Set(int slot, Color tint)
            {
                if (slot < 0) return;
                block.SetColor("_BaseColor", tint);
                block.SetColor("_Color", tint);
                block.SetColor("_EmissionColor", tint * 1.6f);
                _panel.SetPropertyBlock(block, slot);
            }
            Set(_readySlot, relay || ready ? color : Color.black);
            Set(_stopSlot, ready ? Color.black : red);
        }

        private void Pose()
        {
            if (_handles == null) return;
            for (int i = 0; i < _handles.Length; i++)
            {
                float angle = Kind == DoorLock.Power
                    ? Mathf.SmoothStep(-38, 38, (_motion - .4f * i) / .2f)
                    : Mathf.SmoothStep(-44, 44, _motion);
                if (_handles[i] != null) _handles[i].localRotation = Quaternion.Euler(angle, 0, 0);
            }
        }

        private void Update()
        {
            if (!Used || _motion >= 1 || _handles == null) return;
            _motion = Mathf.MoveTowards(_motion, 1, Time.deltaTime / _duration);
            Pose();
        }

        /// <summary>Positive delay marks a pending relay. A later door-open message confirms restoration.</summary>
        public void SetUsed(bool used, float delay = 0f)
        {
            bool restored = used && delay <= 0;
            if (used == Used && restored == _restored) return;
            Used = used;
            _restored = restored;
            _duration = delay > 0 ? delay : .32f;
            if (!used) _motion = 0;
            else if (Kind == DoorLock.Power && restored) _motion = 1;
            Pose();
            Lights();
            if (_lever != null) _lever.localRotation = Quaternion.Euler(used ? -35f : 35f, 0f, 0f);
        }

        public string InteractPrompt(GameObject player) => PromptFor != null ? PromptFor(this, player) : string.Empty;
        public bool CanInteract(GameObject player) => !Used;
        public void Interact(GameObject player) => Use?.Invoke(this, player);
    }
}
