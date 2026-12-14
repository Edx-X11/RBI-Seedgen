// RBI Seed Board: editor builder, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//   EDX Assets > Seed Board > Create Seed Board   (also GameObject > EDX Assets > Seed Board)
// Builds the board with E_DX Udon Core's UI kit, wires every button and saves it as "RBI Seed Board.prefab"
// next to the script, so it can also be dragged into any scene.
#if UNITY_EDITOR
using System;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using VRC.Udon;
using RBI.Core;

namespace RBI.Seeds
{
    public static class EDXSeedBoardBuilder
    {
        private const string LayoutVersion = "2";
        private const float W = 1200f, H = 860f;

        private static string PrefabPath()
        {
            return EDXUIKit.FolderOf(typeof(EDXSeedBoard), "Assets/EDX Assets/Seed Board") + "/RBI Seed Board.prefab";
        }

        [MenuItem("EDX Assets/Seed Board/Create Seed Board", false, 0)]
        [MenuItem("GameObject/EDX Assets/Seed Board", false, 10)]
        public static void Create()
        {
            EDXUIKit.CreateTool("the Seed Board", new Type[] { typeof(EDXSeedBoard) }, PrefabPath(), LayoutVersion, Build, true);
        }

        [MenuItem("EDX Assets/Seed Board/Rebuild Prefab", false, 1)]
        public static void Rebuild()
        {
            EDXUIKit.WhenReady("the Seed Board", new Type[] { typeof(EDXSeedBoard) }, () => EDXUIKit.BuildPrefab(PrefabPath(), Build));
        }

        [MenuItem("EDX Assets/Seed Board/Open seeds.etworks.xyz", false, 20)]
        public static void Site()
        {
            Application.OpenURL("https://seeds.etworks.xyz/");
        }

        private static GameObject Build(UnityEngine.SceneManagement.Scene scene)
        {
            GameObject root = EDXUIKit.Canvas(scene, "RBI Seed Board", W, H, 0.0015f);
            EDXUIKit.MarkLayout(root, LayoutVersion);
            Material card = EDXUIKit.PanelMaterial("Card", 0.1f, 0.006f);
            EDXUIKit.Img(root, "Background", 0, 0, W, H, EDXUIKit.Night, true, EDXUIKit.PanelMaterial("Board", 0.05f, 0.004f, 0.5f));

            EDXUIKit.Txt(root, "Title", 48, 34, 600, 52, "RBI SEEDGEN", 38, EDXUIKit.Rose, TextAnchor.MiddleLeft, FontStyle.Bold);
            EDXUIKit.Txt(root, "Subtitle", 560, 34, 592, 52, "Minecraft: Java Edition seeds", 26, EDXUIKit.Dim, TextAnchor.MiddleRight);

            var board = root.AddUdonSharpComponent<EDXSeedBoard>();
            UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(board);
            if (ub == null || ub.programSource == null)
            {
                Debug.LogError("[EDX Assets] The Seed Board's Udon program wasn't assigned. Let UdonSharp finish compiling, then try again.");
                UnityEngine.Object.DestroyImmediate(root);
                return null;
            }
            Text t; Image i;

            // The seed of the day
            var day = EDXUIKit.Img(root, "Seed Of The Day", 40, 104, 1120, 210, EDXUIKit.Panel, false, card).gameObject;
            EDXUIKit.Txt(day, "Heading", 32, 20, 600, 36, "Seed of the day", 26, EDXUIKit.Dim, TextAnchor.MiddleLeft);
            board.dailyDateText = EDXUIKit.Txt(day, "Date", 32, 58, 700, 44, "", 32, EDXUIKit.Ink, TextAnchor.MiddleLeft);
            board.dailySeedText = EDXUIKit.Txt(day, "Seed", 32, 110, 760, 76, "", 60, EDXUIKit.Blush, TextAnchor.MiddleLeft, FontStyle.Bold);
            EDXUIKit.Btn(day, "Previous Day", 806, 116, 88, 70, "<", 40, ub, "_PreviousDay", out t, out i);
            EDXUIKit.Btn(day, "Today", 902, 116, 110, 70, "Today", 26, ub, "_Today", out t, out i);
            EDXUIKit.Btn(day, "Next Day", 1020, 116, 88, 70, ">", 40, ub, "_NextDay", out t, out i);

            // Make a seed
            var make = EDXUIKit.Img(root, "Make A Seed", 40, 334, 1120, 300, EDXUIKit.Panel, false, card).gameObject;
            EDXUIKit.Btn(make, "Phrase", 32, 24, 150, 70, "Phrase", 28, ub, "_Phrase", out t, out i);
            EDXUIKit.Btn(make, "Random", 192, 24, 150, 70, "Random", 28, ub, "_Random", out t, out i);
            EDXUIKit.Btn(make, "UUID", 352, 24, 130, 70, "UUID", 28, ub, "_Uuid", out t, out i);
            EDXUIKit.Btn(make, "Code", 492, 24, 130, 70, "Code", 28, ub, "_Code", out t, out i);
            board.textInput = EDXUIKit.Input(make, "Your Text", 632, 24, 456, 70, "Type, then Enter", 28, ub, "_FromText", 64);
            board.resultLabelText = EDXUIKit.Txt(make, "Label", 32, 114, 1056, 40, "", 28, EDXUIKit.Rose, TextAnchor.MiddleLeft);
            board.resultSeedText = EDXUIKit.Txt(make, "Seed", 32, 158, 1056, 76, "", 60, EDXUIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            board.resultNoteText = EDXUIKit.Txt(make, "Note", 32, 240, 1056, 40, "", 22, EDXUIKit.Dim, TextAnchor.MiddleLeft);
            // An invisible, read-only copy of the result over it, so desktop players can select an ID and copy it
            board.idField = EDXUIKit.Input(make, "Copyable", 28, 158, 1064, 76, "", 60, null, null, 64);
            board.idField.readOnly = true;
            board.idField.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            board.idField.textComponent.color = new Color(0f, 0f, 0f, 0f);
            board.idField.placeholder.gameObject.SetActive(false);

            // Shared with the room
            var shared = EDXUIKit.Img(root, "Shared", 40, 654, 1120, 160, EDXUIKit.Panel, false, card).gameObject;
            EDXUIKit.Txt(shared, "Heading", 32, 18, 600, 34, "Shared with the room", 24, EDXUIKit.Dim, TextAnchor.MiddleLeft);
            board.sharedText = EDXUIKit.Txt(shared, "Text", 32, 58, 700, 80, "", 28, EDXUIKit.Ink, TextAnchor.MiddleLeft);
            EDXUIKit.Btn(shared, "Share", 752, 64, 160, 70, "Share", 30, ub, "_Share", out t, out i);
            i.color = EDXUIKit.Rose;
            t.color = EDXUIKit.Night;
            EDXUIKit.Btn(shared, "Use Shared", 924, 64, 164, 70, "Use it", 30, ub, "_UseShared", out t, out i);

            EditorUtility.SetDirty(board);
            return root;
        }
    }
}
#endif
