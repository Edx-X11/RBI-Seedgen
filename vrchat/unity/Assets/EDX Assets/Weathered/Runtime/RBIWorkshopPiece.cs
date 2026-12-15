// RBI Weathered: Workshop, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// One piece of furniture for build mode. Pick it up, press Use to turn it, drop it on the floor and it snaps
// into the grid for everyone. Drop it off the floor and it goes back to its shelf spot.
// Needs a VRC Pickup on the same object. Footprint is in grid cells.
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;

namespace RBI.Weathered
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIWorkshopPiece : UdonSharpBehaviour
    {
        public RBIWorkshop workshop;
        [Tooltip("This piece's number in the workshop's list (the builder sets it).")]
        public int index;
        public int footWidth = 1;
        public int footDepth = 1;

        public override void OnPickupUseDown()
        {
            transform.Rotate(0f, 90f, 0f, Space.World);
        }

        public override void OnDrop()
        {
            if (workshop != null) workshop._Dropped(index);
        }
    }
}
