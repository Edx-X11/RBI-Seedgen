// E_DX Udon Core, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// How E_DX tools tell your scripts that something happened. Each tool has a "Listeners" list in the Inspector:
// drag in any UdonBehaviour (UdonSharp or Udon Graph) and give it a public method with the event's name,
// such as _OnSheepFound. The tool calls it on that player's machine, after its own state is up to date.
//
//   public void _OnSheepFound() { confetti.Play(); }
//
// Events run locally on every player who sees the change (late joiners included, for synced tools), so use
// them for effects and local state. To change synced state from an event, follow the usual owner rules.
using VRC.Udon;

namespace RBI.Core
{
    public static class EDXEvents
    {
        /// Calls eventName on every listener that is set and active. Empty names and empty slots are skipped.
        public static void Send(UdonBehaviour[] listeners, string eventName)
        {
            if (listeners == null || string.IsNullOrEmpty(eventName)) return;
            for (int i = 0; i < listeners.Length; i++)
            {
                UdonBehaviour target = listeners[i];
                if (target != null && target.gameObject.activeInHierarchy) target.SendCustomEvent(eventName);
            }
        }
    }
}
