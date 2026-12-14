// E_DX Studio: part of EDX Color Setter, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Makes an object paintable: clicking it (Interact) paints it with the player's chosen colour. Added for you by
// EDX Assets > Studio > Make Selected Paintable, which also fills in the setter and index.
using UdonSharp;
using UnityEngine;

namespace RBI.Studio
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class EDXPaintTarget : UdonSharpBehaviour
    {
        public EDXColorSetter setter;
        [Tooltip("This object's place in the setter's Targets list.")]
        public int index;
        [Tooltip("Paint by clicking the object. Untick to paint only with the brush.")]
        public bool paintOnInteract = true;

        private void Start()
        {
            if (!paintOnInteract) DisableInteractive = true;
            InteractionText = "Paint";
        }

        public override void Interact()
        {
            if (paintOnInteract && setter != null) setter._PaintTarget(index);
        }

        /// Paints this target with the current choice (the brush calls this).
        public void _Paint()
        {
            if (setter != null) setter._PaintTarget(index);
        }
    }
}
