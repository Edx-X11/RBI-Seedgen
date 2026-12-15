// E_DX Studio: part of EDX Color Setter, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Saves what's been painted with an EDX Color Setter, with E_DX Udon Core's Persistence Data Broker: put it on the
// setter's GameObject (or anywhere), point it at the setter and the broker, and give it a key.
using UdonSharp;
using UnityEngine;
using RBI.Core;

namespace RBI.Studio
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIPersistentPaint : RBIPersistentItem
    {
        private void Start() { _JoinBroker(); }

        public EDXColorSetter setter;

        public override string _Capture()
        {
            if (setter == null || setter.colors == null) return "";
            int n = setter.colors.Length;
            int[] v = new int[n * 5];
            for (int i = 0; i < n; i++)
            {
                Color c = setter.colors[i];
                v[i * 5] = Mathf.RoundToInt(c.r * 255f);
                v[i * 5 + 1] = Mathf.RoundToInt(c.g * 255f);
                v[i * 5 + 2] = Mathf.RoundToInt(c.b * 255f);
                v[i * 5 + 3] = Mathf.RoundToInt(c.a * 255f);
                v[i * 5 + 4] = i < setter.materials.Length ? setter.materials[i] : -1;
            }
            return RBIStateCodec.Ints(v);
        }

        public override void _Restore(string value)
        {
            if (setter == null || setter.colors == null) return;
            int n = setter.colors.Length;
            int[] v = RBIStateCodec.ParseInts(value, n * 5);
            Color[] colors = new Color[n];
            int[] materials = new int[n];
            for (int i = 0; i < n; i++)
            {
                colors[i] = new Color(v[i * 5] / 255f, v[i * 5 + 1] / 255f, v[i * 5 + 2] / 255f, v[i * 5 + 3] / 255f);
                materials[i] = v[i * 5 + 4];
            }
            setter._RestorePaint(colors, materials);
        }
    }
}
