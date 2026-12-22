using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace GKBulkDelete
{
    /// <summary>
    /// Shift + left-click items in your inventory to select several, then delete them all at once.
    /// Uses the same removal as the game's own "Destroy", with the game's own yes/no dialog first.
    /// </summary>
    [BepInPlugin("gkbulkdelete.inventory", "GK Bulk Delete", "0.2.0")]
    public class Plugin : BaseUnityPlugin
    {
        public static ManualLogSource Log;
        public static ConfigEntry<bool> CfgConfirm;
        public static ConfigEntry<KeyCode> CfgDeleteKey;
        public static ConfigEntry<bool> CfgTools;

        /// <summary>One selected stack and the list (your inventory, a bag or the tool belt) it sits in.</summary>
        public class Sel { public List<Item> Home; public Item Item; }
        public static readonly List<Sel> Selected = new List<Sel>();

        static readonly AccessTools.FieldRef<InventoryGUI, InventoryPanelGUI> PanelRef = AccessTools.FieldRefAccess<InventoryGUI, InventoryPanelGUI>("_inventory_panel");
        static readonly FieldInfo StateField = AccessTools.Field(typeof(InventoryGUI), "_inventory_state");
        static readonly MethodInfo RedrawMethod = AccessTools.Method(typeof(InventoryGUI), "Redraw");

        static Texture2D _px;

        /// <summary>Where the action bar is on screen (GUI coords), so the game's UI underneath doesn't also take the click.</summary>
        public static Rect BarRect;
        public static int BarFrame = -10;
        bool _dialogOpen;

        void Awake()
        {
            Log = Logger;
            CfgConfirm = Config.Bind("General", "Confirm", true, "Ask before deleting the selected items.");
            CfgDeleteKey = Config.Bind("General", "DeleteKey", KeyCode.Delete, "Key that deletes the selected items while the inventory is open.");
            CfgTools = Config.Bind("General", "DestroyTools", true, "Lets you destroy tools, weapons and armour, equipped or not. Takes effect the next time the game starts.");
            new Harmony("gkbulkdelete.inventory").PatchAll();
            Log.LogInfo("GK Bulk Delete 0.2.0 loaded.");
        }

        public static InventoryGUI Inv
        {
            get { try { return GUIElements.me?.inventory; } catch { return null; } }
        }

        public static bool InvOpen
        {
            get { var i = Inv; return i != null && i.is_shown; }
        }

        /// <summary>True with only your inventory open (no bag): the one state where shift-click means nothing to the game.</summary>
        public static bool Standard(InventoryGUI inv)
        {
            try { return StateField?.GetValue(inv)?.ToString() == "Standart"; } catch { return false; }
        }

        public static InventoryPanelGUI Panel(InventoryGUI inv)
        {
            try { return PanelRef(inv); } catch { return null; }
        }

        public static bool CanDelete(Item it)
        {
            if (it == null || it.IsEmpty() || it.definition == null || it.definition.player_cant_throw_out) return false;
            return (CfgTools.Value && Tools.IsTool(it.definition)) || !Tools.IsEquipped(it);
        }

        static bool StillThere(Sel s) => s.Home != null && s.Home.Contains(s.Item) && !s.Item.IsEmpty();

        void Update()
        {
            if (!InvOpen) { if (Selected.Count > 0) Selected.Clear(); _dialogOpen = false; return; }
            Selected.RemoveAll(s => !StillThere(s));
            if (Selected.Count > 0 && !_dialogOpen && Input.GetKeyDown(CfgDeleteKey.Value)) AskDelete();
        }

        void AskDelete()
        {
            if (Selected.Count == 0) return;
            if (!CfgConfirm.Value) { DeleteSelected(); return; }
            _dialogOpen = true;
            try
            {
                GUIElements.me.dialog.OpenYesNo(Tools.Question(Selected.Select(s => s.Item).ToList()),
                    () => { _dialogOpen = false; DeleteSelected(); },
                    () => { _dialogOpen = false; },
                    () => { _dialogOpen = false; });
            }
            catch (Exception e) { _dialogOpen = false; Log.LogWarning("Could not open the dialog: " + e.Message); }
        }

        static void DeleteSelected()
        {
            int stacks = 0, items = 0;
            foreach (var s in Selected.ToList())
            {
                if (!StillThere(s) || !CanDelete(s.Item)) continue;
                // remove exactly this stack: the game's RemoveItem takes from the last stack of the same item
                int n = s.Item.value;
                try { if (s.Home.RemoveAll(x => ReferenceEquals(x, s.Item)) > 0) { stacks++; items += n; } }
                catch (Exception e) { Log.LogWarning("Could not delete " + s.Item.id + ": " + e.Message); }
            }
            Selected.Clear();
            Redraw();
            Log.LogInfo("Deleted " + stacks + " stacks (" + items + " items).");
        }

        public static void Redraw()
        {
            try { var inv = Inv; if (inv != null) RedrawMethod?.Invoke(inv, null); }
            catch (Exception e) { Log.LogWarning("Redraw: " + e.Message); }
        }

        /// <summary>The cell showing this item, in the inventory or on the tool belt.</summary>
        static BaseItemCellGUI CellOf(InventoryGUI inv, InventoryPanelGUI panel, Item item)
        {
            if (inv.toolbelt_items != null)
                foreach (var t in inv.toolbelt_items)
                    if (t.item != null && t.item.item == item) return t.item;
            return panel.GetItemCellGuiForItem(item);
        }

        // ---------------- drawing ----------------

        static Texture2D Px
        {
            get
            {
                if (_px == null) { _px = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave }; _px.SetPixel(0, 0, Color.white); _px.Apply(); }
                return _px;
            }
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, Px); GUI.color = old;
        }

        static void Frame(Rect r, Color c, float t)
        {
            Fill(new Rect(r.x, r.y, r.width, t), c); Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Fill(new Rect(r.x, r.y, t, r.height), c); Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        /// <summary>Screen rect (GUI coords, y down) of something drawn by the game's UI camera.</summary>
        static Rect ScreenRect(Vector3[] corners)
        {
            var cam = MainGame.me?.gui_cam;
            if (cam == null || corners == null) return Rect.zero;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var c in corners)
            {
                var p = cam.WorldToScreenPoint(c);
                float gy = Screen.height - p.y;
                x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, gy); y1 = Mathf.Max(y1, gy);
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        void OnGUI()
        {
            if (Selected.Count == 0 || !InvOpen) return;
            var inv = Inv;
            var panel = Panel(inv);
            if (panel == null) return;
            float k = GameArt.UiK;
            GUI.depth = -500;

            // mark each selected cell
            var red = new Color(0.85f, 0.15f, 0.12f, 1f);
            foreach (var s in Selected)
            {
                BaseItemCellGUI cell = null;
                try { cell = CellOf(inv, panel, s.Item); } catch { }
                if (cell == null || !cell.gameObject.activeInHierarchy) continue;
                var w = cell.widget;
                if (w == null) continue;
                var r = ScreenRect(w.worldCorners);
                if (r.width < 2) continue;
                Fill(r, new Color(red.r, red.g, red.b, 0.28f));
                Frame(r, red, GameArt.ArtPx);
            }

            // the action bar under the inventory, in the game's own window frame, font and words
            Rect area;
            try
            {
                var b = NGUIMath.CalculateAbsoluteWidgetBounds(panel.transform);
                area = ScreenRect(new[] { b.min, b.max, new Vector3(b.min.x, b.max.y, b.min.z), new Vector3(b.max.x, b.min.y, b.min.z) });
            }
            catch { area = new Rect(Screen.width / 2f - 200 * k, Screen.height / 2f, 400 * k, 10); }
            // the game's own HUD size
            float vw = 300, vh = 58;
            var bar = new Rect(area.center.x / k - vw / 2, area.yMax / k + 6, vw, vh);
            float sh = Screen.height / k, sw = Screen.width / k;
            if (bar.yMax > sh - 4) bar.y = area.y / k - vh - 6;
            bar.x = Mathf.Clamp(bar.x, 4, sw - vw - 4);
            bar.y = Mathf.Clamp(bar.y, 4, sh - vh - 4);
            BarRect = new Rect(bar.x * k, bar.y * k, bar.width * k, bar.height * k); BarFrame = Time.frameCount;

            var oldM = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1));
            GameArt.RefK = 1f;
            try
            {
                Ledger.Window(bar);
                float pad = Mathf.Max(10f, Ledger.Margin + 2f);
                var inner = new Rect(bar.x + pad, bar.y + pad - 2, bar.width - pad * 2, bar.height - pad * 2 + 4);
                var del = new Rect(inner.x, inner.y, inner.width * 0.58f, inner.height);
                var can = new Rect(del.xMax + 8, inner.y, inner.xMax - del.xMax - 8, inner.height);
                string destroy = GJL.L("destroy") + " (" + Selected.Count + ")";
                if (Ledger.Button(del, destroy, Ledger.Red, Ledger.Text, 15, !_dialogOpen)) AskDelete();
                if (Ledger.Button(can, GJL.L("cancel"), Ledger.Dark, Ledger.Text, 15, !_dialogOpen)) Selected.Clear();
            }
            finally { GUI.matrix = oldM; GameArt.RefK = 0f; }
        }
    }

    /// <summary>Shift + left-click on an item with only your inventory open: select / unselect it instead of using it.</summary>
    [HarmonyPatch(typeof(InventoryGUI), "OnItemPressedItem")]
    static class SelectOnShiftClick
    {
        static bool Prefix(InventoryGUI __instance, Item item)
        {
            try
            {
                if (BaseGUI.for_gamepad) return true;
                if (!(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))) return true;
                if (Input.GetMouseButtonDown(1) || Input.GetMouseButton(1) || Input.GetMouseButtonUp(1)) return true; // right-click keeps its menu
                if (!Plugin.Standard(__instance)) return true; // with a bag open, shift-click moves whole stacks: leave that alone
                if (item == null || item.IsEmpty()) return false;

                var hit = Plugin.Selected.FirstOrDefault(s => s.Item == item);
                if (hit != null) { Plugin.Selected.Remove(hit); return false; }
                if (!Plugin.CanDelete(item)) return false; // quest items can't be thrown out

                var home = Tools.HomeOf(item);
                if (home != null) Plugin.Selected.Add(new Plugin.Sel { Home = home, Item = item });
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("select: " + e.Message);
                return true;
            }
        }
    }
}

namespace GKBulkDelete
{
    /// <summary>The game's UI asks "what's under the mouse?" here. Over our bar the answer is "nothing", so a click on
    /// Delete selected / Clear doesn't also press the tab or button drawn behind it.</summary>
    [HarmonyPatch(typeof(UICamera), nameof(UICamera.Raycast), typeof(Vector3))]
    static class BlockClicksUnderBar
    {
        static bool Prefix(Vector3 inPos, ref bool __result)
        {
            if (Plugin.Selected.Count == 0 || Time.frameCount - Plugin.BarFrame > 2) return true;
            var gui = new Vector2(inPos.x, Screen.height - inPos.y);
            if (!Plugin.BarRect.Contains(gui)) return true;
            __result = false;
            return false;
        }
    }
}
