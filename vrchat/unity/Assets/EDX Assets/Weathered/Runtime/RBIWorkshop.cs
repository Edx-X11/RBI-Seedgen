// RBI Weathered: Workshop, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Build mode: a floor with a grid, and pieces of furniture players arrange. Turn build mode on, pick pieces up,
// drop them where you want: they snap to the grid, never overlap, and everyone sees the same room.
// With an RBI Persistence Data Broker set, the room is remembered between visits (by the broker's keepers).
//
// Placements are one int per piece (cell * 4 + quarter turns, -1 on the shelf): 40 pieces is 160 bytes synced.
// Pieces move for others when they're dropped, not while held, so nothing fights a VRC Object Sync.
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;
using RBI.Core;

namespace RBI.Weathered
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBIWorkshop : RBIPersistentItem
    {
        [Header("Floor")]
        [Tooltip("The floor's corner: grid x runs along its right, z along its forward, y is the floor surface.")]
        public Transform floor;
        public float cellSize = 0.5f;
        public int width = 12;
        public int depth = 10;
        [Tooltip("The grid lines, shown only in build mode.")]
        public GameObject gridLines;

        [Header("Pieces")]
        public RBIWorkshopPiece[] pieces;
        [Tooltip("Where each piece waits when it's not placed (same order as Pieces).")]
        public Transform[] shelfSpots;

        [Header("Who can build")]
        [Tooltip("Off: anyone. On: only the broker's keepers (or the instance owner without a broker).")]
        public bool keepersOnly = false;

        [Header("Events")]
        public UdonBehaviour[] listeners;
        public string changedEvent = "_OnWorkshopChanged";

        // One packed placement per piece; hidden, it's set in play.
        [UdonSynced] [HideInInspector] public int[] placed = new int[0];
        [System.NonSerialized] public bool building;
        private bool _ready;

        private void Start()
        {
            _JoinBroker();
            if (pieces == null) pieces = new RBIWorkshopPiece[0];
            if (placed == null || placed.Length != pieces.Length)
            {
                placed = new int[pieces.Length];
                for (int i = 0; i < placed.Length; i++) placed[i] = WorkshopRules.Unplaced;
            }
            _ready = true;
            SetBuilding(false);
            Apply();
        }

        // ------------------------------------------------------------ build mode (local)

        public void _ToggleBuild() { SetBuilding(!building); }
        public void _BuildOn() { SetBuilding(true); }
        public void _BuildOff() { SetBuilding(false); }

        private bool MayBuild()
        {
            if (!keepersOnly) return true;
            if (broker != null) return broker._IsKeeper();
            return Networking.IsInstanceOwner;
        }

        private void SetBuilding(bool on)
        {
            building = on && MayBuild();
            if (gridLines != null) gridLines.SetActive(building);
            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i] == null) continue;
                VRCPickup pickup = (VRCPickup)pieces[i].GetComponent(typeof(VRCPickup));
                if (pickup == null) continue;
                if (!building) pickup.Drop();
                pickup.pickupable = building;
            }
        }

        /// Clears the room: every piece back to its shelf.
        public void _ClearAll()
        {
            if (!MayBuild()) return;
            TakeOwnership();
            for (int i = 0; i < placed.Length; i++) placed[i] = WorkshopRules.Unplaced;
            Commit();
        }

        // ------------------------------------------------------------ placing

        public void _Dropped(int i)
        {
            if (i < 0 || i >= pieces.Length || pieces[i] == null || floor == null) return;
            if (!building) { Apply(); return; }
            RBIWorkshopPiece piece = pieces[i];
            Vector3 local = floor.InverseTransformPoint(piece.transform.position);
            float yaw = (Quaternion.Inverse(floor.rotation) * piece.transform.rotation).eulerAngles.y;
            int rot = WorkshopRules.QuarterOf(yaw);
            int fw = WorkshopRules.FootW(piece.footWidth, piece.footDepth, rot);
            int fd = WorkshopRules.FootD(piece.footWidth, piece.footDepth, rot);

            int cell = -1;
            if (local.y > -0.5f && local.y < 2.5f)
                cell = WorkshopRules.Fit(WorkshopRules.CornerFor(local.x, local.z, fw, fd, cellSize, width, depth), fw, fd, width, depth);
            if (cell >= 0 && Blocked(i, cell, fw, fd)) cell = -1;

            TakeOwnership();
            placed[i] = WorkshopRules.Pack(cell, rot);
            Commit();
        }

        private bool Blocked(int self, int cell, int fw, int fd)
        {
            for (int j = 0; j < pieces.Length; j++)
            {
                if (j == self || pieces[j] == null || placed[j] < 0) continue;
                int r = WorkshopRules.RotOfPacked(placed[j]);
                if (WorkshopRules.Overlaps(cell, fw, fd, WorkshopRules.CellOfPacked(placed[j]),
                        WorkshopRules.FootW(pieces[j].footWidth, pieces[j].footDepth, r),
                        WorkshopRules.FootD(pieces[j].footWidth, pieces[j].footDepth, r), width)) return true;
            }
            return false;
        }

        private void TakeOwnership()
        {
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
        }

        private void Commit()
        {
            Apply();
            RequestSerialization();
            EDXEvents.Send(listeners, changedEvent);
        }

        public override void OnDeserialization()
        {
            if (!_ready) return;
            Apply();
            EDXEvents.Send(listeners, changedEvent);
        }

        private void Apply()
        {
            if (floor == null) return;
            for (int i = 0; i < pieces.Length && i < placed.Length; i++)
            {
                RBIWorkshopPiece piece = pieces[i];
                if (piece == null) continue;
                VRCPickup pickup = (VRCPickup)piece.GetComponent(typeof(VRCPickup));
                if (pickup != null && pickup.IsHeld && pickup.currentPlayer != null && pickup.currentPlayer.isLocal) continue;
                if (placed[i] < 0)
                {
                    if (shelfSpots != null && i < shelfSpots.Length && shelfSpots[i] != null)
                        piece.transform.SetPositionAndRotation(shelfSpots[i].position, shelfSpots[i].rotation);
                    continue;
                }
                int rot = WorkshopRules.RotOfPacked(placed[i]);
                int fw = WorkshopRules.FootW(piece.footWidth, piece.footDepth, rot);
                int fd = WorkshopRules.FootD(piece.footWidth, piece.footDepth, rot);
                Vector3 c = WorkshopRules.Centre(WorkshopRules.CellOfPacked(placed[i]), fw, fd, cellSize, width);
                piece.transform.SetPositionAndRotation(floor.TransformPoint(c), floor.rotation * Quaternion.Euler(0f, rot * 90f, 0f));
                Rigidbody body = (Rigidbody)piece.GetComponent(typeof(Rigidbody));
                if (body != null) { body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            }
        }

        /// How many pieces are placed (for your own scripts or a counter).
        public int _PlacedCount()
        {
            int n = 0;
            for (int i = 0; i < placed.Length; i++) if (placed[i] >= 0) n++;
            return n;
        }

        // ------------------------------------------------------------ saving

        public override string _Capture() { return RBIStateCodec.Ints(placed); }

        public override void _Restore(string value)
        {
            int[] v = RBIStateCodec.ParseInts(value, placed.Length);
            // A save from before pieces were added has fewer entries: the new pieces stay on the shelf.
            int saved = WorkshopRules.EntriesIn(value);
            TakeOwnership();
            for (int i = 0; i < placed.Length; i++)
            {
                int c = WorkshopRules.CellOfPacked(v[i]);
                placed[i] = i < saved && c >= 0 && c < width * depth ? v[i] : WorkshopRules.Unplaced;
            }
            Commit();
        }
    }
}
