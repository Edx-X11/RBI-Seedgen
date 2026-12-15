// E_DX Udon Core: RBI Persistence, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// The base for anything the Persistence Data Broker saves. Give it a key unique in the world and point it at the
// broker. To save something of your own, extend it:
//   public class MyLamp : RBIPersistentItem
//   {
//       private void Start() { _JoinBroker(); }
//       public override string _Capture() { return on ? "1" : "0"; }
//       public override void _Restore(string value) { SetOn(value == "1"); }   // sync it the usual way
//   }
using UdonSharp;
using UnityEngine;

namespace RBI.Core
{
    // No sync mode here: each kind of item sets its own (a transform needs none, toggles and values are Manual).
    public abstract class RBIPersistentItem : UdonSharpBehaviour
    {
        [Tooltip("Unique in this world, and the same between uploads, or the save won't find it.")]
        public string key = "";
        public RBIDataBroker broker;

        // No Start here: UdonSharp can't let a subclass replace a base class's Start. Every item calls _JoinBroker()
        // from its own Start instead.

        /// Tells the broker about this item. Call it from your item's Start.
        public void _JoinBroker()
        {
            if (broker != null) broker._Register(this);
        }

        /// What to save, as text.
        public virtual string _Capture() { return ""; }

        /// Puts a saved value back. Runs on the keeper's machine: take ownership and sync as usual.
        public virtual void _Restore(string value) { }
    }
}
