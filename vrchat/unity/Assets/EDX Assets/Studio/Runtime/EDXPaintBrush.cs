// E_DX Studio: part of EDX Color Setter, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// A paint brush to pick up: aim it and pull the trigger (or click, on desktop) to paint the paintable object it
// points at, up to reach metres away. Made by EDX Assets > Studio > Create Color Setter, with a VRC Pickup.
using UdonSharp;
using UnityEngine;

namespace RBI.Studio
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class EDXPaintBrush : UdonSharpBehaviour
    {
        [Tooltip("Where the paint comes out; it points along its blue (Z) axis.")]
        public Transform tip;
        public float reach = 8f;
        [Tooltip("Which layers the brush can hit (paintable objects need a collider on one of them).")]
        public LayerMask layers = ~0;
        public AudioSource splat;

        public override void OnPickupUseDown()
        {
            Transform from = tip != null ? tip : transform;
            RaycastHit hit;
            if (!Physics.Raycast(from.position, from.forward, out hit, reach, layers, QueryTriggerInteraction.Ignore)) return;
            if (hit.collider == null) return;
            EDXPaintTarget target = hit.collider.GetComponent<EDXPaintTarget>();
            if (target == null) target = hit.collider.GetComponentInParent<EDXPaintTarget>();
            if (target == null) return;
            target._Paint();
            if (splat != null) splat.PlayOneShot(splat.clip);
        }
    }
}
