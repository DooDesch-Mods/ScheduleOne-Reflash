using DooDesch.Compat;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppScheduleOne.Messaging;
using Il2CppScheduleOne.UI.Phone.Delivery;

namespace Reflash.Game
{
    /// <summary>
    /// Reads of vanilla members that differ between game 0.4.7 and 0.4.8, so one DLL runs on both.
    ///
    /// 0.4.8 moved display text to Unity Localization: a quest title, a message line or a shop name is now resolved
    /// for the player's language by a display getter, and the old plain-string fields are gone or hold the English
    /// original only. Every text read here asks for the display getter first and falls back to the 0.4.7 member, so
    /// the phone shows what the vanilla screen shows in either version. Members are looked up by name at runtime
    /// (<see cref="GameCompat"/>) because a method that names a member the running game lacks cannot be JIT-compiled.
    /// </summary>
    internal static class GameVersion
    {
        // ---------------------------------------------------------------- NPCs and dealers

        /// <summary>First plus last name. 0.4.7: FullName, 0.4.8: LongDisplayName (localized).</summary>
        internal static string NpcName(object npc) => GameCompat.NpcFullName(npc);

        /// <summary>The dealer's home label. 0.4.7 only: 0.4.8 removed it and its management screen shows none.</summary>
        internal static string DealerHome(object dealerData) =>
            GameCompat.TryGet<string>(dealerData, out var home, "HomeName") ? home ?? "" : "";

        // ---------------------------------------------------------------- quests

        /// <summary>Quest title as the journal shows it. 0.4.7: Title, 0.4.8: DisplayTitle.</summary>
        internal static string QuestTitle(object quest) => GameCompat.QuestTitle(quest);

        /// <summary>Quest description as the journal shows it. 0.4.7: Description, 0.4.8: DisplayDescription (the
        /// old field is left empty there).</summary>
        internal static string QuestDescription(object quest) =>
            GameCompat.Get<string>(quest, "DisplayDescription", "Description") ?? "";

        /// <summary>The quest's subtitle. 0.4.7 only: 0.4.8 dropped it.</summary>
        internal static string QuestSubtitle(object quest) =>
            GameCompat.TryGet<string>(quest, out var sub, "Subtitle") ? sub ?? "" : "";

        /// <summary>Quest step title. 0.4.7: Title, 0.4.8: DisplayTitle.</summary>
        internal static string EntryTitle(object entry) =>
            GameCompat.Get<string>(entry, "DisplayTitle", "Title", "title") ?? "";

        /// <summary>
        /// Time left on an expiring quest. 0.4.7 has Quest.GetExpiryText ("3 hrs"); 0.4.8 removed it and the journal
        /// formats the minutes with TimeManager.FormatCompact ("1d 3h 5m"), so that is what is called there.
        /// </summary>
        internal static string QuestExpiry(object quest, int minsLeft)
        {
            if (quest == null) return "";

            var legacy = GameCompat.FindMethod(quest.GetType(), new[] { "GetExpiryText" }, 0);
            if (legacy != null) return GameCompat.Call(quest, new[] { "GetExpiryText" }) as string ?? "";

            return GameCompat.CallStatic(typeof(Il2CppScheduleOne.GameTime.TimeManager), new[] { "FormatCompact" }, minsLeft, true, true) as string ?? "";
        }

        // ---------------------------------------------------------------- messaging

        /// <summary>Whether the message was sent by the player. 0.4.7: sender, 0.4.8: Sender.</summary>
        internal static bool FromPlayer(Message message) =>
            GameCompat.Get<Message.ESenderType>(message, "Sender", "sender") == Message.ESenderType.Player;

        internal static bool EndOfGroup(Message message) => GameCompat.Get<bool>(message, "EndOfGroup", "endOfGroup");

        /// <summary>A line in the thread, in the player's language. 0.4.7 holds a plain string; 0.4.8 holds a
        /// resolvable text that needs the conversation's context to resolve.</summary>
        internal static string MessageText(Message message, MSGConversation conversation)
        {
            if (message == null) return "";
            if (GameCompat.TryGet<string>(message, out var plain, "text")) return plain ?? "";
            return GameCompat.Call(message, new[] { "GetText" }, ContextOf(conversation)) as string ?? "";
        }

        /// <summary>An answer the player can pick, in the player's language.</summary>
        internal static string ResponseText(Response response, MSGConversation conversation)
        {
            if (response == null) return "";
            if (GameCompat.TryGet<string>(response, out var plain, "text")) return plain ?? "";
            return GameCompat.Call(response, new[] { "GetText" }, ContextOf(conversation)) as string ?? "";
        }

        /// <summary>A canned line the player can send, in the player's language. 0.4.7: Text, 0.4.8:
        /// GetResolvedText().</summary>
        internal static string SendableText(SendableMessage sendable)
        {
            if (sendable == null) return "";
            if (GameCompat.TryGet<string>(sendable, out var plain, "Text")) return plain ?? "";
            return GameCompat.Call(sendable, new[] { "GetResolvedText" }) as string ?? "";
        }

        internal static bool DisablesDefaultResponse(Response response) =>
            GameCompat.Get<bool>(response, "DisableDefaultResponseBehaviour", "disableDefaultResponseBehaviour");

        /// <summary>The struct a resolvable text is resolved against. Boxed; null on 0.4.7, which has none.</summary>
        private static object ContextOf(MSGConversation conversation) =>
            GameCompat.Get<object>(conversation, "ResolverContext");

        // ---------------------------------------------------------------- phone shop sheet

        private static bool _sheetTitleWarned;

        /// <summary>
        /// Title of a supplier's order sheet. 0.4.7 sets it through the TitleLabel field; 0.4.8 has no such field and
        /// the title is a localized label authored into the sheet, so the label named "Title" is read instead.
        /// </summary>
        internal static string SheetTitle(Il2CppScheduleOne.UI.Phone.PhoneShopInterface sheet)
        {
            if (sheet == null) return "";
            if (GameCompat.TryGet<object>(sheet, out var label, "TitleLabel")) return LabelText(label);

            var labels = sheet.GetComponentsInChildren<Il2CppTMPro.TextMeshProUGUI>(true);
            if (labels != null)
                for (int i = 0; i < labels.Length; i++)
                    if (labels[i] != null && labels[i].gameObject.name == "Title") return labels[i].text ?? "";

            if (!_sheetTitleWarned)
            {
                _sheetTitleWarned = true;
                Core.Log.Warning("[Reflash/messages] order sheet has no title label on this game version, the title is shown empty");
            }
            return "";
        }

        /// <summary>Subtitle of a supplier's order sheet. 0.4.7: SubtitleLabel (Text), 0.4.8: _subtitle (TMP).</summary>
        internal static string SheetSubtitle(Il2CppScheduleOne.UI.Phone.PhoneShopInterface sheet) =>
            LabelText(GameCompat.Get<object>(sheet, "SubtitleLabel", "_subtitle"));

        /// <summary>The text of a uGUI Text or TextMeshPro label, whichever the running game uses.</summary>
        internal static string LabelText(object label) =>
            label == null ? "" : GameCompat.Get<string>(label, "text") ?? "";

        // ---------------------------------------------------------------- delivery

        /// <summary>The shop's stable id. 0.4.7: MatchingShopInterfaceName, 0.4.8: MatchingShopInterfaceCode.</summary>
        internal static string ShopKey(DeliveryShop shop) =>
            GameCompat.TryGet<string>(shop, out var key, "MatchingShopInterfaceCode", "MatchingShopInterfaceName")
                ? key ?? ""
                : "";

        /// <summary>
        /// The key a delivery or receipt names its shop by. 0.4.8 stores a ShopCode (StoreName is a leftover that
        /// is empty on new orders); 0.4.7 has only StoreName.
        /// </summary>
        internal static string ShopKeyOf(object deliveryOrReceipt)
        {
            if (GameCompat.TryGet<string>(deliveryOrReceipt, out var code, "ShopCode") && !string.IsNullOrEmpty(code)) return code;
            return GameCompat.TryGet<string>(deliveryOrReceipt, out var name, "StoreName") ? name ?? "" : "";
        }

        /// <summary>The shop colour authored on the card. 0.4.7 only: 0.4.8 removed the field, and the page then
        /// uses its own default.</summary>
        internal static bool TryShopColour(DeliveryShop shop, out UnityEngine.Color colour) =>
            GameCompat.TryGet(shop, out colour, "ShopColor");

        /// <summary>The label an order-panel total is written to. Text on 0.4.7, TextMeshPro on 0.4.8.</summary>
        internal static string ShopLabel(DeliveryShop shop, string field) =>
            LabelText(GameCompat.Get<object>(shop, field));

        /// <summary>One of the shop's two dropdowns, whichever component type the running game uses.</summary>
        internal static DropdownRef ShopDropdown(DeliveryShop shop, bool dock) =>
            dock
                ? DropdownRef.Of(GameCompat.Get<Il2CppObjectBase>(shop, "_loadingDockDropdown", "LoadingDockDropdown"))
                : DropdownRef.Of(GameCompat.Get<Il2CppObjectBase>(shop, "_destinationDropdown", "DestinationDropdown"));

        // ---------------------------------------------------------------- time

        /// <summary>
        /// The in-game clock the way the game writes it, with the AM/PM designator. 0.4.7: Get12HourTime(time,
        /// appendDesignator), 0.4.8 added a trailing hideTrailingZeros that defaults to false, which is 0.4.7's output.
        /// </summary>
        internal static string Time12(int time)
        {
            var type = typeof(Il2CppScheduleOne.GameTime.TimeManager);
            string[] names = { "Get12HourTime" };

            object text = GameCompat.FindMethod(type, names, 3) != null
                ? GameCompat.CallStatic(type, names, (float)time, true, false)
                : GameCompat.CallStatic(type, names, (float)time, true);
            return text as string ?? "";
        }

        // ---------------------------------------------------------------- map

        /// <summary>The label fade range of the map app. Instance fields on 0.4.7, static on 0.4.8.</summary>
        internal static float MapLabelScroll(object mapApp, string name)
        {
            if (GameCompat.TryGet<float>(mapApp, out var value, name)) return value;
            return GameCompat.GetStatic<float>(mapApp.GetType(), name);
        }

        // ---------------------------------------------------------------- money

        /// <summary>The online balance as the game's own accessor reads it. 0.4.7: SyncAccessor_onlineBalance,
        /// 0.4.8: SyncAccessor__onlineBalance.</summary>
        internal static float OnlineBalance(object moneyManager) =>
            GameCompat.Get<float>(moneyManager, "SyncAccessor__onlineBalance", "SyncAccessor_onlineBalance");
    }

    /// <summary>
    /// A dropdown that is a uGUI Dropdown on 0.4.7 and a TextMeshPro TMP_Dropdown on 0.4.8. Both types exist in both
    /// versions, so naming them here is safe; only which one a shop holds differs.
    /// </summary>
    internal readonly struct DropdownRef
    {
        private readonly UnityEngine.UI.Dropdown _legacy;
        private readonly Il2CppTMPro.TMP_Dropdown _tmp;

        private DropdownRef(UnityEngine.UI.Dropdown legacy, Il2CppTMPro.TMP_Dropdown tmp)
        {
            _legacy = legacy;
            _tmp = tmp;
        }

        internal static DropdownRef Of(Il2CppObjectBase component) =>
            component == null
                ? default
                : new DropdownRef(component.TryCast<UnityEngine.UI.Dropdown>(), component.TryCast<Il2CppTMPro.TMP_Dropdown>());

        internal bool Exists => _legacy != null || _tmp != null;

        internal int Count => _tmp != null ? _tmp.options.Count : _legacy != null ? _legacy.options.Count : 0;

        internal string TextAt(int index) => _tmp != null ? _tmp.options[index].text : _legacy.options[index].text;

        internal int Value
        {
            get => _tmp != null ? _tmp.value : _legacy != null ? _legacy.value : 0;
            set
            {
                if (_tmp != null) _tmp.value = value;
                else if (_legacy != null) _legacy.value = value;
            }
        }
    }
}
