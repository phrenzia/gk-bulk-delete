using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace GKBulkDelete
{
    /// <summary>
    /// The game marks its tools as "can't be thrown out". This lifts that for tools, weapons and armour only,
    /// so quest items stay protected, and handles tools that are on the tool belt.
    /// </summary>
    public static class Tools
    {
        public static bool IsTool(ItemDefinition d)
        {
            if (d == null || string.IsNullOrEmpty(d.id)) return false;
            return d.equipment_type != ItemDefinition.EquipmentType.None || IsHandTool(d.id);
        }

        /// <summary>Chisels and pens are tools too, but the game doesn't give them a tool type.</summary>
        static bool IsHandTool(string id) =>
            id.StartsWith("chisel:", StringComparison.Ordinal) || id.StartsWith("pen:", StringComparison.Ordinal);

        static bool SameKind(ItemDefinition a, ItemDefinition b)
        {
            if (a == null || b == null) return false;
            if (a.equipment_type != ItemDefinition.EquipmentType.None) return a.equipment_type == b.equipment_type;
            return b.equipment_type == ItemDefinition.EquipmentType.None && IsHandTool(a.id) && IsHandTool(b.id)
                && a.id.Split(':')[0] == b.id.Split(':')[0];
        }

        public static void Unlock(GameBalance balance)
        {
            if (balance == null || !Plugin.CfgTools.Value) return;
            int n = 0;
            foreach (var d in balance.items_data)
                if (d != null && d.player_cant_throw_out && IsTool(d)) { d.player_cant_throw_out = false; n++; }
            Plugin.Log.LogInfo("Tools can be destroyed (" + n + " unlocked).");
        }

        public static bool IsEquipped(Item it)
        {
            try { return it.is_equipped || MainGame.me.player.data.secondary_inventory.Contains(it); } catch { return false; }
        }

        /// <summary>The list this exact item sits in: your inventory, a bag in it, or the tool belt. Null if it isn't on you.</summary>
        public static List<Item> HomeOf(Item it)
        {
            var data = MainGame.me?.player?.data;
            if (data == null || it == null) return null;
            if (data.inventory.Contains(it)) return data.inventory;
            if (data.secondary_inventory.Contains(it)) return data.secondary_inventory;
            foreach (var bag in data.inventory)
                if (bag != null && bag.is_bag && bag.inventory != null && bag.inventory.Contains(it)) return bag.inventory;
            return null;
        }

        /// <summary>True if destroying these leaves you without any tool of some kind you have now.</summary>
        static bool LeavesNone(ICollection<Item> going)
        {
            var data = MainGame.me.player.data;
            var have = data.inventory.Concat(data.secondary_inventory)
                .Concat(data.inventory.Where(b => b != null && b.is_bag && b.inventory != null).SelectMany(b => b.inventory))
                .Where(i => i != null && !i.IsEmpty()).ToList();
            return going.Any(g => IsTool(g.definition) && !have.Any(h => !going.Contains(h) && SameKind(g.definition, h.definition)));
        }

        /// <summary>The game's own "Destroy ...?" text, plus a warning when it's your last tool of that kind.</summary>
        public static string Question(ICollection<Item> items, int show = 6)
        {
            var names = items.Select(i =>
            {
                string n = i.definition.GetItemName();
                if (i.value > 1) n += " (" + i.value + ")";
                return IsEquipped(i) ? n + " (equipped)" : n;
            }).ToList();
            string list = string.Join(", ", names.Take(show)) + (names.Count > show ? ", +" + (names.Count - show) : "");
            string text = GJL.L("destroy_question", list);
            try { if (LeavesNone(items)) text += "\nYou have no other tool of this kind."; }
            catch (Exception e) { Plugin.Log.LogWarning("last tool check: " + e.Message); }
            return text;
        }

        /// <summary>Removes exactly this item, never another one with the same name.</summary>
        public static bool Remove(Item it)
        {
            var home = HomeOf(it);
            return home != null && home.RemoveAll(x => ReferenceEquals(x, it)) > 0;
        }
    }

    [HarmonyPatch(typeof(GameBalance), nameof(GameBalance.LoadGameBalance))]
    static class UnlockTools
    {
        static void Postfix()
        {
            try { Tools.Unlock(GameBalance.me); }
            catch (Exception e) { Plugin.Log.LogWarning("Could not unlock tools: " + e); }
        }
    }

    /// <summary>
    /// "Destroy" on a tool. The game's version acts on the last item hovered in the inventory panel, and for a tool on
    /// the belt that is some other item. This one destroys the tool that was clicked. Other items use the game's version.
    /// </summary>
    [HarmonyPatch]
    static class DestroyTool
    {
        static Item _clicked;

        [HarmonyPatch(typeof(InventoryGUI), "OnItemPressedItem"), HarmonyPrefix, HarmonyPriority(Priority.First)]
        static void Remember(Item item) { _clicked = item; }

        [HarmonyPatch(typeof(InventoryGUI), "OnDestroyItem"), HarmonyPrefix]
        static bool Ask(InventoryGUI __instance)
        {
            try
            {
                bool pad = BaseGUI.for_gamepad;
                Item it = _clicked;
                if (pad)
                {
                    var focus = __instance.gamepad_controller?.focused_item;
                    bool belt = focus != null && focus.GetComponent<ToolbeltItemGUI>() != null;
                    it = belt ? focus.GetComponent<BaseItemCellGUI>()?.item : __instance.selected_item;
                    if (belt && (it == null || it.IsEmpty())) return false; // empty belt slot: nothing to destroy
                }
                if (it == null || it.IsEmpty() || !Tools.IsTool(it.definition)) return true;
                if (it.definition.player_cant_throw_out || Tools.HomeOf(it) == null) return false;
                if (pad)
                {
                    __instance.button_tips.Deactivate();
                    TooltipBubbleGUI.ChangeAvaibility(false);
                }
                GUIElements.me.dialog.OpenYesNo(Tools.Question(new[] { it }), () =>
                {
                    if (!Tools.Remove(it)) return;
                    Plugin.Log.LogInfo("Destroyed " + it.id + ".");
                    Plugin.Redraw();
                });
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("destroy tool: " + e);
                return false; // never fall through to the game's version for a tool: it could remove a different item
            }
        }
    }
}
